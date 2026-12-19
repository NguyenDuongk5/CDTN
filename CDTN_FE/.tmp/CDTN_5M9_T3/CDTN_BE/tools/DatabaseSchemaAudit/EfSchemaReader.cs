using CDTN.DAL;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DatabaseSchemaAudit;

public static class EfSchemaReader
{
    public static SchemaDescription ReadRuntime(AppDbContext context)
    {
        var designTimeModel = context.GetService<IDesignTimeModel>().Model;
        var migrations = context.Database.GetMigrations()
            .Select(id => new MigrationSpec(id, designTimeModel.GetProductVersion()))
            .ToArray();
        return ReadModel(designTimeModel, "EF runtime model", migrations);
    }

    public static SchemaDescription ReadSnapshot()
    {
        var snapshotType = typeof(AppDbContext).Assembly
            .GetType("CDTN.DAL.Migrations.AppDbContextModelSnapshot", throwOnError: true)!;
        var snapshot = (ModelSnapshot)Activator.CreateInstance(snapshotType, nonPublic: true)!;
        return ReadModel(snapshot.Model, "EF migration snapshot", []);
    }

    public static SchemaDescription ReadModel(
        IModel model,
        string source,
        IReadOnlyList<MigrationSpec>? migrations = null)
    {
        var modelCollation = model.GetCollation();
        var modelCharSet = Annotation(model, "MySql:CharSet");
        var tables = new Dictionary<string, TableSpec>(StringComparer.OrdinalIgnoreCase);

        foreach (var entity in model.GetEntityTypes().Where(x => x.GetTableName() is not null))
        {
            var tableName = entity.GetTableName()!;
            var store = StoreObjectIdentifier.Table(tableName, entity.GetSchema());
            var tableCollation = entity.GetCollation() ?? modelCollation;
            var columns = new Dictionary<string, ColumnSpec>(StringComparer.OrdinalIgnoreCase);

            foreach (var property in entity.GetProperties())
            {
                var columnName = property.GetColumnName(store);
                if (columnName is null) continue;
                var storeType = property.GetColumnType(store) ?? property.GetRelationalTypeMapping().StoreType;
                var isText = IsTextStoreType(storeType);
                var generated = property.GetComputedColumnSql(store);
                columns[columnName] = new ColumnSpec(
                    columnName,
                    storeType,
                    property.IsColumnNullable(store),
                    FormatDefault(
                        property.FindAnnotation("Relational:DefaultValue")?.Value,
                        property.FindAnnotation("Relational:DefaultValueSql")?.Value?.ToString()),
                    null,
                    isText ? Annotation(property, "MySql:CharSet") ?? modelCharSet : null,
                    isText ? property.GetCollation() ?? tableCollation : null,
                    generated,
                    generated is null ? null : property.GetIsStored(store),
                    property.GetMaxLength(),
                    BaseStoreType(storeType),
                    property.ValueGenerated.ToString());
            }

            var primary = entity.FindPrimaryKey();
            var primarySpec = primary is null ? null : new KeySpec(
                primary.GetName() ?? "PRIMARY",
                primary.Properties.Select(x => x.GetColumnName(store)!).ToArray());

            var indexes = entity.GetIndexes()
                .Select(x => new IndexSpec(
                    x.GetDatabaseName(store) ?? x.Name ?? throw new InvalidOperationException("Unnamed EF index."),
                    x.Properties.Select(p => p.GetColumnName(store)!).ToArray(),
                    x.IsUnique))
                .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);
            foreach (var key in entity.GetKeys().Where(x => !x.IsPrimaryKey()))
            {
                var name = key.GetName() ?? throw new InvalidOperationException("Unnamed EF alternate key.");
                indexes[name] = new IndexSpec(name,
                    key.Properties.Select(x => x.GetColumnName(store)!).ToArray(), true);
            }

            var foreignKeys = new Dictionary<string, ForeignKeySpec>(StringComparer.OrdinalIgnoreCase);
            foreach (var foreignKey in entity.GetForeignKeys())
            {
                var principalTable = foreignKey.PrincipalEntityType.GetTableName();
                if (principalTable is null) continue;
                var principalStore = StoreObjectIdentifier.Table(
                    principalTable, foreignKey.PrincipalEntityType.GetSchema());
                var name = foreignKey.GetConstraintName(store, principalStore);
                if (name is null) continue;
                foreignKeys[name] = new ForeignKeySpec(
                    name,
                    foreignKey.Properties.Select(x => x.GetColumnName(store)!).ToArray(),
                    principalTable,
                    foreignKey.PrincipalKey.Properties.Select(x => x.GetColumnName(principalStore)!).ToArray(),
                    DeleteAction(foreignKey.DeleteBehavior),
                    null);
            }

            var checks = entity.GetCheckConstraints()
                .Select(x => new CheckSpec(x.Name ?? throw new InvalidOperationException("Unnamed EF check constraint."), x.Sql))
                .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);

            tables[tableName] = new TableSpec(
                tableName, null, tableCollation, entity.GetComment(), columns,
                primarySpec, indexes, foreignKeys, checks, entity.GetSchema());
        }

        return new SchemaDescription
        {
            Source = source,
            CharacterSet = modelCharSet,
            Collation = modelCollation,
            Tables = tables,
            Migrations = migrations ?? []
        };
    }

    private static string? Annotation(IReadOnlyAnnotatable value, string name) =>
        value.FindAnnotation(name)?.Value?.ToString();

    private static string? FormatDefault(object? value, string? sql)
    {
        if (!string.IsNullOrWhiteSpace(sql)) return sql;
        if (value is null) return null;
        return value switch
        {
            bool b => b ? "1" : "0",
            DateTime date => date.ToString("yyyy-MM-dd HH:mm:ss.ffffff"),
            _ => value.ToString()
        };
    }

    private static bool IsTextStoreType(string storeType)
    {
        var normalized = storeType.ToLowerInvariant();
        return normalized.Contains("char") || normalized.Contains("text");
    }

    private static string BaseStoreType(string storeType)
    {
        var bracket = storeType.IndexOf('(');
        return (bracket < 0 ? storeType : storeType[..bracket]).Trim();
    }

    private static string DeleteAction(DeleteBehavior behavior) => behavior switch
    {
        DeleteBehavior.Cascade => "CASCADE",
        DeleteBehavior.SetNull => "SET NULL",
        DeleteBehavior.NoAction => "NO ACTION",
        _ => "RESTRICT"
    };
}
