using System.Text.Json.Serialization;

namespace DatabaseSchemaAudit;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DifferenceKind { Match, Missing, Extra, Different, Unknown }

public sealed record ColumnSpec(
    string Name, string StoreType, bool Nullable, string? DefaultValue, string? Extra,
    string? CharacterSet, string? Collation, string? GeneratedExpression,
    bool? IsStored, long? MaxLength, string? DataType = null, string? ValueGeneration = null);

public sealed record IndexSpec(
    string Name, IReadOnlyList<string> Columns, bool Unique,
    string? IndexType = null, IReadOnlyList<long?>? PrefixLengths = null);

public sealed record ForeignKeySpec(
    string Name, IReadOnlyList<string> Columns, string PrincipalTable,
    IReadOnlyList<string> PrincipalColumns, string? OnDelete, string? OnUpdate);

public sealed record KeySpec(string Name, IReadOnlyList<string> Columns);
public sealed record CheckSpec(string Name, string Expression, bool? Enforced = null);

public sealed record TableSpec(
    string Name, string? Engine, string? Collation, string? Comment,
    IReadOnlyDictionary<string, ColumnSpec> Columns, KeySpec? PrimaryKey,
    IReadOnlyDictionary<string, IndexSpec> Indexes,
    IReadOnlyDictionary<string, ForeignKeySpec> ForeignKeys,
    IReadOnlyDictionary<string, CheckSpec> Checks, string? Schema = null);

public sealed record MigrationSpec(string Id, string? ProductVersion);

public sealed class SchemaDescription
{
    public string Source { get; init; } = "";
    public string? DatabaseName { get; init; }
    public string? DatabaseVersion { get; init; }
    public string? CharacterSet { get; init; }
    public string? Collation { get; init; }
    public IReadOnlyDictionary<string, TableSpec> Tables { get; init; }
        = new Dictionary<string, TableSpec>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<MigrationSpec> Migrations { get; init; } = [];
}

public sealed record SchemaDifference(
    DifferenceKind Kind, string Component, string Path,
    string? Expected, string? Actual, string? Note = null);

public sealed class AuditSummary
{
    public int Match { get; init; }
    public int Missing { get; init; }
    public int Extra { get; init; }
    public int Different { get; init; }
    public int Unknown { get; init; }
    public bool IsMatch => Missing == 0 && Extra == 0 && Different == 0;
}

public sealed record SchemaTotals(
    int Tables, int Columns, int PrimaryKeys, int ForeignKeys, int Indexes,
    int UniqueIndexes, int CheckConstraints, int GeneratedColumns, int Migrations)
{
    public static SchemaTotals From(SchemaDescription schema) => new(
        schema.Tables.Count,
        schema.Tables.Values.Sum(x => x.Columns.Count),
        schema.Tables.Values.Count(x => x.PrimaryKey is not null),
        schema.Tables.Values.Sum(x => x.ForeignKeys.Count),
        schema.Tables.Values.Sum(x => x.Indexes.Count),
        schema.Tables.Values.Sum(x => x.Indexes.Values.Count(i => i.Unique)),
        schema.Tables.Values.Sum(x => x.Checks.Count),
        schema.Tables.Values.Sum(x => x.Columns.Values.Count(c => !string.IsNullOrWhiteSpace(c.GeneratedExpression))),
        schema.Migrations.Count);
}

public sealed class AuditReport
{
    public DateTime GeneratedAtUtc { get; init; }
    public string ConnectionTarget { get; init; } = "";
    public SchemaDescription EfModel { get; init; } = new();
    public SchemaDescription Snapshot { get; init; } = new();
    public SchemaDescription Database { get; init; } = new();
    public IReadOnlyList<SchemaDifference> ModelVsDatabase { get; init; } = [];
    public IReadOnlyList<SchemaDifference> SnapshotVsDatabase { get; init; } = [];
    public IReadOnlyList<SchemaDifference> ModelVsSnapshot { get; init; } = [];
    public AuditSummary DatabaseSummary { get; init; } = new();
    public AuditSummary SnapshotDatabaseSummary { get; init; } = new();
    public AuditSummary SnapshotSummary { get; init; } = new();
    public SchemaTotals EfTotals { get; init; } = SchemaTotals.From(new());
    public SchemaTotals SnapshotTotals { get; init; } = SchemaTotals.From(new());
    public SchemaTotals DatabaseTotals { get; init; } = SchemaTotals.From(new());
}
