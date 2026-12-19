using MySqlConnector;

namespace DatabaseSchemaAudit;

public sealed class MySqlSchemaReader(MySqlConnection connection, string databaseName)
{
    public async Task<SchemaDescription> ReadAsync(CancellationToken cancellationToken = default)
    {
        var schema = (await QueryAsync(
            "SELECT schema_name, default_character_set_name, default_collation_name " +
            "FROM information_schema.schemata WHERE schema_name = @db",
            cancellationToken)).SingleOrDefault()
            ?? throw new InvalidOperationException("Target database was not found in information_schema.");

        var version = (await QueryAsync("SELECT VERSION() AS version", cancellationToken)).Single()["version"];
        var tableRows = await QueryAsync(
            "SELECT table_name, engine, table_collation, table_comment " +
            "FROM information_schema.tables WHERE table_schema = @db AND table_type = 'BASE TABLE' " +
            "ORDER BY table_name", cancellationToken);
        var businessTables = tableRows
            .Where(x => !EqualsIgnoreCase(x["table_name"], "__EFMigrationsHistory"))
            .ToArray();

        var columnRows = await QueryAsync(
            "SELECT table_name, column_name, data_type, column_type, is_nullable, column_default, extra, " +
            "character_set_name, collation_name, generation_expression, character_maximum_length " +
            "FROM information_schema.columns WHERE table_schema = @db " +
            "AND table_name <> '__EFMigrationsHistory' ORDER BY table_name, ordinal_position",
            cancellationToken);
        var primaryRows = await QueryAsync(
            "SELECT table_name, constraint_name, column_name, ordinal_position " +
            "FROM information_schema.key_column_usage WHERE constraint_schema = @db " +
            "AND constraint_name = 'PRIMARY' ORDER BY table_name, ordinal_position", cancellationToken);
        var indexRows = await QueryAsync(
            "SELECT table_name, index_name, non_unique, index_type, seq_in_index, " +
            "COALESCE(column_name, expression) AS index_column, sub_part " +
            "FROM information_schema.statistics WHERE table_schema = @db AND index_name <> 'PRIMARY' " +
            "AND table_name <> '__EFMigrationsHistory' ORDER BY table_name, index_name, seq_in_index",
            cancellationToken);
        var foreignKeyRows = await QueryAsync(
            "SELECT k.table_name, k.constraint_name, k.column_name, k.referenced_table_name, " +
            "k.referenced_column_name, k.ordinal_position, r.delete_rule, r.update_rule " +
            "FROM information_schema.key_column_usage k " +
            "JOIN information_schema.referential_constraints r " +
            "ON r.constraint_schema = k.constraint_schema AND r.constraint_name = k.constraint_name " +
            "AND r.table_name = k.table_name " +
            "WHERE k.constraint_schema = @db AND k.referenced_table_name IS NOT NULL " +
            "ORDER BY k.table_name, k.constraint_name, k.ordinal_position", cancellationToken);
        var checkRows = await QueryAsync(
            "SELECT tc.table_name, tc.constraint_name, cc.check_clause, tc.enforced " +
            "FROM information_schema.table_constraints tc " +
            "JOIN information_schema.check_constraints cc " +
            "ON cc.constraint_schema = tc.constraint_schema AND cc.constraint_name = tc.constraint_name " +
            "WHERE tc.constraint_schema = @db AND tc.constraint_type = 'CHECK' " +
            "ORDER BY tc.table_name, tc.constraint_name", cancellationToken);

        var tables = new Dictionary<string, TableSpec>(StringComparer.OrdinalIgnoreCase);
        foreach (var tableRow in businessTables)
        {
            var name = Required(tableRow, "table_name");
            var columns = columnRows.Where(x => EqualsIgnoreCase(x["table_name"], name))
                .Select(x => new ColumnSpec(
                    Required(x, "column_name"),
                    Required(x, "column_type"),
                    string.Equals(x["is_nullable"], "YES", StringComparison.OrdinalIgnoreCase),
                    x["column_default"], x["extra"], x["character_set_name"], x["collation_name"],
                    EmptyToNull(x["generation_expression"]),
                    IsGenerated(x["extra"]) ? IsStored(x["extra"]) : null,
                    LongOrNull(x["character_maximum_length"]), x["data_type"], x["extra"]))
                .ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);

            var pkRows = primaryRows.Where(x => EqualsIgnoreCase(x["table_name"], name)).ToArray();
            var primary = pkRows.Length == 0 ? null : new KeySpec(
                Required(pkRows[0], "constraint_name"),
                pkRows.OrderBy(x => LongOrNull(x["ordinal_position"]) ?? 0)
                    .Select(x => Required(x, "column_name")).ToArray());

            var indexes = indexRows.Where(x => EqualsIgnoreCase(x["table_name"], name))
                .GroupBy(x => Required(x, "index_name"), StringComparer.OrdinalIgnoreCase)
                .Select(group =>
                {
                    var rows = group.OrderBy(x => LongOrNull(x["seq_in_index"]) ?? 0).ToArray();
                    var prefixes = rows.Select(x => LongOrNull(x["sub_part"])).ToArray();
                    return new IndexSpec(group.Key,
                        rows.Select(x => Required(x, "index_column")).ToArray(),
                        rows[0]["non_unique"] == "0", rows[0]["index_type"],
                        prefixes.Any(x => x is not null) ? prefixes : null);
                }).ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);

            var foreignKeys = foreignKeyRows.Where(x => EqualsIgnoreCase(x["table_name"], name))
                .GroupBy(x => Required(x, "constraint_name"), StringComparer.OrdinalIgnoreCase)
                .Select(group =>
                {
                    var rows = group.OrderBy(x => LongOrNull(x["ordinal_position"]) ?? 0).ToArray();
                    return new ForeignKeySpec(group.Key,
                        rows.Select(x => Required(x, "column_name")).ToArray(),
                        Required(rows[0], "referenced_table_name"),
                        rows.Select(x => Required(x, "referenced_column_name")).ToArray(),
                        rows[0]["delete_rule"], rows[0]["update_rule"]);
                }).ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);

            var checks = checkRows.Where(x => EqualsIgnoreCase(x["table_name"], name))
                .Select(x => new CheckSpec(Required(x, "constraint_name"), Required(x, "check_clause"),
                    string.Equals(x["enforced"], "YES", StringComparison.OrdinalIgnoreCase)))
                .ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);

            tables[name] = new TableSpec(name, tableRow["engine"], tableRow["table_collation"],
                tableRow["table_comment"], columns, primary, indexes, foreignKeys, checks, databaseName);
        }

        var migrations = tableRows.Any(x => EqualsIgnoreCase(x["table_name"], "__EFMigrationsHistory"))
            ? (await QueryAsync(
                "SELECT migration_id, product_version FROM `__EFMigrationsHistory` ORDER BY migration_id",
                cancellationToken)).Select(x => new MigrationSpec(
                    Required(x, "migration_id"), x["product_version"])).ToArray()
            : [];

        return new SchemaDescription
        {
            Source = "MySQL information_schema",
            DatabaseName = schema["schema_name"],
            DatabaseVersion = version,
            CharacterSet = schema["default_character_set_name"],
            Collation = schema["default_collation_name"],
            Tables = tables,
            Migrations = migrations
        };
    }

    private async Task<List<Dictionary<string, string?>>> QueryAsync(
        string sql, CancellationToken cancellationToken)
    {
        if (!sql.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Schema audit permits SELECT statements only.");

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        if (sql.Contains("@db", StringComparison.Ordinal))
            command.Parameters.AddWithValue("@db", databaseName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<Dictionary<string, string?>>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var row = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < reader.FieldCount; i++)
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : Convert.ToString(reader.GetValue(i));
            rows.Add(row);
        }
        return rows;
    }

    private static string Required(IReadOnlyDictionary<string, string?> row, string key) =>
        row[key] ?? throw new InvalidOperationException($"information_schema returned NULL for {key}.");
    private static bool EqualsIgnoreCase(string? value, string expected) =>
        string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
    private static bool IsGenerated(string? extra) =>
        extra?.Contains("GENERATED", StringComparison.OrdinalIgnoreCase) == true;
    private static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
    private static bool IsStored(string? extra) =>
        extra?.Contains("STORED", StringComparison.OrdinalIgnoreCase) == true;
    private static long? LongOrNull(string? value) => long.TryParse(value, out var result) ? result : null;
}
