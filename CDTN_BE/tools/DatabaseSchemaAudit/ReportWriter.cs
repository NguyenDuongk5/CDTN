using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DatabaseSchemaAudit;

public static class ReportWriter
{
    public static async Task<(string JsonPath, string MarkdownPath)> WriteAsync(
        AuditReport report, string outputDirectory, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(outputDirectory);
        var jsonPath = Path.GetFullPath(Path.Combine(outputDirectory, "schema-audit.json"));
        var markdownPath = Path.GetFullPath(Path.Combine(outputDirectory, "schema-audit.md"));
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter() }
        };
        await File.WriteAllTextAsync(jsonPath, JsonSerializer.Serialize(report, options), cancellationToken);
        await File.WriteAllTextAsync(markdownPath, ToMarkdown(report), cancellationToken);
        return (jsonPath, markdownPath);
    }

    private static string ToMarkdown(AuditReport report)
    {
        var text = new StringBuilder();
        text.AppendLine("# Database schema audit");
        text.AppendLine();
        text.AppendLine($"- Generated (UTC): `{report.GeneratedAtUtc:O}`");
        text.AppendLine($"- Target: `{Escape(report.ConnectionTarget)}`");
        text.AppendLine($"- MySQL: `{Escape(report.Database.DatabaseVersion)}`");
        text.AppendLine($"- Database charset/collation: `{Escape(report.Database.CharacterSet)}` / `{Escape(report.Database.Collation)}`");
        text.AppendLine($"- EF tables / database tables: `{report.EfModel.Tables.Count}` / `{report.Database.Tables.Count}`");
        text.AppendLine();
        text.AppendLine("## Object totals");
        text.AppendLine();
        text.AppendLine("| Source | Tables | Columns | PK | FK | Indexes | Unique indexes | Checks | Generated columns | Migrations |");
        text.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
        TotalsRow(text, "EF runtime", report.EfTotals);
        TotalsRow(text, "Migration snapshot", report.SnapshotTotals);
        TotalsRow(text, "MySQL", report.DatabaseTotals);
        text.AppendLine();
        text.AppendLine("## Summary");
        text.AppendLine();
        text.AppendLine("| Comparison | Match | Missing | Extra | Different | Unknown | Overall |");
        text.AppendLine("|---|---:|---:|---:|---:|---:|---|");
        SummaryRow(text, "EF runtime vs MySQL", report.DatabaseSummary);
        SummaryRow(text, "EF migration snapshot vs MySQL", report.SnapshotDatabaseSummary);
        SummaryRow(text, "EF runtime vs snapshot", report.SnapshotSummary);
        text.AppendLine();
        text.AppendLine("## Migration history");
        text.AppendLine();
        text.AppendLine("| Migration | Expected version | Applied version | Result |");
        text.AppendLine("|---|---|---|---|");
        var expected = report.EfModel.Migrations.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
        var actual = report.Database.Migrations.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var id in expected.Keys.Union(actual.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(x => x))
        {
            var hasExpected = expected.TryGetValue(id, out var left);
            var hasActual = actual.TryGetValue(id, out var right);
            var result = hasExpected && hasActual ? "MATCH" : hasExpected ? "MISSING" : "EXTRA";
            text.AppendLine($"| `{Escape(id)}` | `{Escape(left?.ProductVersion)}` | `{Escape(right?.ProductVersion)}` | {result} |");
        }
        Differences(text, "EF runtime vs MySQL differences", report.ModelVsDatabase);
        Differences(text, "EF migration snapshot vs MySQL differences", report.SnapshotVsDatabase);
        Differences(text, "EF runtime vs migration snapshot differences", report.ModelVsSnapshot);
        text.AppendLine();
        text.AppendLine("## Notes");
        text.AppendLine();
        text.AppendLine("- `UNKNOWN` means the EF relational model has no portable metadata for a MySQL-only property; it is not automatically a schema error.");
        text.AppendLine("- The audit is read-only. Every database command is guarded to start with `SELECT`.");
        return text.ToString();
    }

    private static void SummaryRow(StringBuilder text, string name, AuditSummary summary) =>
        text.AppendLine($"| {name} | {summary.Match} | {summary.Missing} | {summary.Extra} | {summary.Different} | {summary.Unknown} | {(summary.IsMatch ? "MATCH" : "DIFFERENCES")} |");

    private static void TotalsRow(StringBuilder text, string name, SchemaTotals totals) =>
        text.AppendLine($"| {name} | {totals.Tables} | {totals.Columns} | {totals.PrimaryKeys} | {totals.ForeignKeys} | {totals.Indexes} | {totals.UniqueIndexes} | {totals.CheckConstraints} | {totals.GeneratedColumns} | {totals.Migrations} |");

    private static void Differences(StringBuilder text, string title, IReadOnlyList<SchemaDifference> differences)
    {
        text.AppendLine();
        text.AppendLine($"## {title}");
        text.AppendLine();
        var relevant = differences.Where(x => x.Kind != DifferenceKind.Match).ToArray();
        if (relevant.Length == 0)
        {
            text.AppendLine("No differences.");
            return;
        }
        text.AppendLine("| Result | Component | Path | Expected | Actual | Note |");
        text.AppendLine("|---|---|---|---|---|---|");
        foreach (var item in relevant)
            text.AppendLine($"| {item.Kind.ToString().ToUpperInvariant()} | {Escape(item.Component)} | `{Escape(item.Path)}` | `{Escape(item.Expected)}` | `{Escape(item.Actual)}` | {Escape(item.Note)} |");
    }

    private static string Escape(string? value) =>
        (value ?? "—").Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
}
