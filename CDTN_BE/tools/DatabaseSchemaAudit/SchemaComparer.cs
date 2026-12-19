using System.Text.RegularExpressions;

namespace DatabaseSchemaAudit;

public sealed class SchemaComparer
{
    public IReadOnlyList<SchemaDifference> Compare(SchemaDescription expected, SchemaDescription actual)
    {
        var result = new List<SchemaDifference>();
        CompareScalar(result, "DATABASE", "charset", expected.CharacterSet, actual.CharacterSet, Token);
        CompareScalar(result, "DATABASE", "collation", expected.Collation, actual.Collation, Token);
        CompareNamed(result, expected.Tables, actual.Tables, "TABLE", CompareTable);
        CompareMigrations(result, expected.Migrations, actual.Migrations);
        return result;
    }

    public static AuditSummary Summarize(IEnumerable<SchemaDifference> differences)
    {
        var counts = differences.GroupBy(x => x.Kind).ToDictionary(x => x.Key, x => x.Count());
        return new AuditSummary
        {
            Match = counts.GetValueOrDefault(DifferenceKind.Match),
            Missing = counts.GetValueOrDefault(DifferenceKind.Missing),
            Extra = counts.GetValueOrDefault(DifferenceKind.Extra),
            Different = counts.GetValueOrDefault(DifferenceKind.Different),
            Unknown = counts.GetValueOrDefault(DifferenceKind.Unknown)
        };
    }

    private static void CompareTable(List<SchemaDifference> result, TableSpec expected, TableSpec actual, string path)
    {
        CompareScalar(result, "TABLE", $"{path}.collation", expected.Collation, actual.Collation, Token);
        if (expected.Engine is null)
            result.Add(new(DifferenceKind.Unknown, "TABLE", $"{path}.engine", null, actual.Engine,
                "EF Core model does not define a portable storage engine."));
        else
            CompareScalar(result, "TABLE", $"{path}.engine", expected.Engine, actual.Engine, Token);
        CompareNamed(result, expected.Columns, actual.Columns, "COLUMN", CompareColumn, path);
        CompareOptional(result, expected.PrimaryKey, actual.PrimaryKey, "PRIMARY_KEY", $"{path}.PRIMARY", CompareKey);
        CompareNamed(result, expected.Indexes, actual.Indexes, "INDEX", CompareIndex, path);
        CompareNamed(result, expected.ForeignKeys, actual.ForeignKeys, "FOREIGN_KEY", CompareForeignKey, path);
        CompareNamed(result, expected.Checks, actual.Checks, "CHECK", CompareCheck, path);
    }

    private static void CompareColumn(List<SchemaDifference> result, ColumnSpec expected, ColumnSpec actual, string path)
    {
        CompareScalar(result, "COLUMN", $"{path}.type", expected.StoreType, actual.StoreType, NormalizeStoreType);
        CompareScalar(result, "COLUMN", $"{path}.nullable", expected.Nullable.ToString(), actual.Nullable.ToString(), Token);
        CompareScalar(result, "COLUMN", $"{path}.default", expected.DefaultValue, actual.DefaultValue, Default);
        CompareScalar(result, "COLUMN", $"{path}.charset", expected.CharacterSet, actual.CharacterSet, Token);
        CompareScalar(result, "COLUMN", $"{path}.collation", expected.Collation, actual.Collation, Token);
        CompareScalar(result, "COLUMN", $"{path}.generated", expected.GeneratedExpression, actual.GeneratedExpression, NormalizeExpression);
        if (expected.IsStored is not null || actual.IsStored is not null)
            CompareScalar(result, "COLUMN", $"{path}.stored", expected.IsStored?.ToString(), actual.IsStored?.ToString(), Token);
        if (expected.MaxLength is not null)
            CompareScalar(result, "COLUMN", $"{path}.maxLength", expected.MaxLength?.ToString(), actual.MaxLength?.ToString(), Token);
    }

    private static void CompareKey(List<SchemaDifference> result, KeySpec expected, KeySpec actual, string path) =>
        CompareSequence(result, "PRIMARY_KEY", $"{path}.columns", expected.Columns, actual.Columns);

    private static void CompareIndex(List<SchemaDifference> result, IndexSpec expected, IndexSpec actual, string path)
    {
        CompareSequence(result, "INDEX", $"{path}.columns", expected.Columns, actual.Columns);
        CompareScalar(result, "INDEX", $"{path}.unique", expected.Unique.ToString(), actual.Unique.ToString(), Token);
        if (expected.PrefixLengths is not null || actual.PrefixLengths is not null)
            CompareSequence(result, "INDEX", $"{path}.prefixLengths",
                (expected.PrefixLengths ?? []).Select(x => x?.ToString() ?? "NULL").ToArray(),
                (actual.PrefixLengths ?? []).Select(x => x?.ToString() ?? "NULL").ToArray());
    }

    private static void CompareForeignKey(List<SchemaDifference> result, ForeignKeySpec expected, ForeignKeySpec actual, string path)
    {
        CompareSequence(result, "FOREIGN_KEY", $"{path}.columns", expected.Columns, actual.Columns);
        CompareScalar(result, "FOREIGN_KEY", $"{path}.principalTable", expected.PrincipalTable, actual.PrincipalTable, Token);
        CompareSequence(result, "FOREIGN_KEY", $"{path}.principalColumns", expected.PrincipalColumns, actual.PrincipalColumns);
        CompareScalar(result, "FOREIGN_KEY", $"{path}.onDelete", expected.OnDelete, actual.OnDelete, Action);
        if (expected.OnUpdate is null)
            result.Add(new(DifferenceKind.Unknown, "FOREIGN_KEY", $"{path}.onUpdate", null, actual.OnUpdate,
                "EF Core metadata does not expose a portable ON UPDATE action."));
        else
            CompareScalar(result, "FOREIGN_KEY", $"{path}.onUpdate", expected.OnUpdate, actual.OnUpdate, Action);
    }

    private static void CompareCheck(List<SchemaDifference> result, CheckSpec expected, CheckSpec actual, string path)
    {
        CompareScalar(result, "CHECK", $"{path}.expression", expected.Expression, actual.Expression, NormalizeExpression);
        if (expected.Enforced is null)
            result.Add(new(DifferenceKind.Unknown, "CHECK", $"{path}.enforced", null, actual.Enforced?.ToString(),
                "EF Core metadata does not expose MySQL CHECK enforcement state."));
        else
            CompareScalar(result, "CHECK", $"{path}.enforced", expected.Enforced?.ToString(), actual.Enforced?.ToString(), Token);
    }

    private static void CompareMigrations(List<SchemaDifference> result, IReadOnlyList<MigrationSpec> expected, IReadOnlyList<MigrationSpec> actual)
    {
        var left = expected.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
        var right = actual.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var id in left.Keys.Union(right.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(x => x))
        {
            if (!right.TryGetValue(id, out var actualMigration))
                result.Add(new(DifferenceKind.Missing, "MIGRATION", id, left[id].ProductVersion, null));
            else if (!left.TryGetValue(id, out var expectedMigration))
                result.Add(new(DifferenceKind.Extra, "MIGRATION", id, null, actualMigration.ProductVersion));
            else
                CompareScalar(result, "MIGRATION", $"{id}.productVersion", expectedMigration.ProductVersion,
                    actualMigration.ProductVersion, Token);
        }
    }

    private static void CompareNamed<T>(List<SchemaDifference> result,
        IReadOnlyDictionary<string, T> expected, IReadOnlyDictionary<string, T> actual,
        string component, Action<List<SchemaDifference>, T, T, string> compare, string? parent = null)
    {
        foreach (var name in expected.Keys.Union(actual.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(x => x))
        {
            var path = parent is null ? name : $"{parent}.{name}";
            if (!actual.TryGetValue(name, out var actualValue))
                result.Add(new(DifferenceKind.Missing, component, path, "present", null));
            else if (!expected.TryGetValue(name, out var expectedValue))
                result.Add(new(DifferenceKind.Extra, component, path, null, "present"));
            else
            {
                result.Add(new(DifferenceKind.Match, component, path, "present", "present"));
                compare(result, expectedValue, actualValue, path);
            }
        }
    }

    private static void CompareOptional<T>(List<SchemaDifference> result, T? expected, T? actual,
        string component, string path, Action<List<SchemaDifference>, T, T, string> compare) where T : class
    {
        if (expected is null && actual is null) result.Add(new(DifferenceKind.Match, component, path, null, null));
        else if (expected is not null && actual is null) result.Add(new(DifferenceKind.Missing, component, path, "present", null));
        else if (expected is null) result.Add(new(DifferenceKind.Extra, component, path, null, "present"));
        else compare(result, expected, actual!, path);
    }

    private static void CompareSequence(List<SchemaDifference> result, string component, string path,
        IReadOnlyList<string> expected, IReadOnlyList<string> actual) =>
        CompareScalar(result, component, path, string.Join(",", expected), string.Join(",", actual), Token);

    private static void CompareScalar(List<SchemaDifference> result, string component, string path,
        string? expected, string? actual, Func<string?, string?> normalize)
    {
        result.Add(new(normalize(expected) == normalize(actual) ? DifferenceKind.Match : DifferenceKind.Different,
            component, path, expected, actual));
    }

    internal static string? NormalizeStoreType(string? value)
    {
        if (value is null) return null;
        var normalized = Regex.Replace(value.Trim().ToLowerInvariant(), @"\s+", " ");
        normalized = Regex.Replace(normalized, @"\bint\(11\)", "int");
        normalized = Regex.Replace(normalized, @"\bbigint\(20\)", "bigint");
        normalized = Regex.Replace(normalized, @"datetime\(0\)", "datetime");
        return Regex.Replace(normalized, @"timestamp\(0\)", "timestamp");
    }

    internal static string? NormalizeExpression(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var normalized = value.Trim().Replace("`", "").Replace("\\'", "'").ToLowerInvariant();
        normalized = Regex.Replace(normalized, @"_[a-z0-9]+(?=')", "");
        return Regex.Replace(normalized, @"[\s()]", "");
    }

    private static string? Default(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().Trim('(', ')').ToLowerInvariant();
    private static string? Token(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();
    private static string? Action(string? value) => Token(value)?.Replace("no action", "restrict");
}
