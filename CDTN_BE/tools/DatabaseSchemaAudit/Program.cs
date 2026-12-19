using System.Reflection;
using CDTN.DAL;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

namespace DatabaseSchemaAudit;

internal static class Program
{
    private const string DefaultConnectionName = "FacultyIntegrationTest";
    private const string DefaultAllowedDatabase = "cdtn_faculty_test_20261101155931";

    public static async Task<int> Main(string[] args)
    {
        try
        {
            var options = Arguments.Parse(args);
            var configuration = new ConfigurationBuilder()
                .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
                .AddEnvironmentVariables()
                .Build();
            var connectionName = options.ConnectionName
                ?? Environment.GetEnvironmentVariable("CDTN_SCHEMA_AUDIT_CONNECTION_NAME")
                ?? DefaultConnectionName;
            var raw = configuration.GetConnectionString(connectionName)
                ?? throw new InvalidOperationException($"ConnectionStrings:{connectionName} was not found in User Secrets or environment configuration.");
            var builder = new MySqlConnectionStringBuilder(raw);
            if (!string.IsNullOrWhiteSpace(options.DatabaseName))
                builder.Database = options.DatabaseName;
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                DefaultAllowedDatabase,
                "cdtn_5m6_fresh_test",
                "cdtn_5m6_upgrade_test"
            };
            if (string.IsNullOrWhiteSpace(builder.Database) || !allowed.Contains(builder.Database))
                throw new InvalidOperationException("Refusing connection: configured database is not in the schema-audit allowlist.");

            await using var connection = new MySqlConnection(builder.ConnectionString);
            await connection.OpenAsync();
            await using (var verify = connection.CreateCommand())
            {
                verify.CommandText = "SELECT DATABASE()";
                var selected = Convert.ToString(await verify.ExecuteScalarAsync());
                if (string.IsNullOrWhiteSpace(selected) || !allowed.Contains(selected) ||
                    !string.Equals(selected, builder.Database, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("SELECT DATABASE() did not return the allowlisted configured database.");
            }

            var target = $"server={MaskServer(builder.Server)};port={builder.Port};database={builder.Database}";
            Console.WriteLine($"DATABASE_VERIFIED={builder.Database}");
            Console.WriteLine($"TARGET={target}");
            Console.WriteLine("MODE=READ_ONLY_SELECT");

            var dbOptions = new DbContextOptionsBuilder<AppDbContext>();
            DbSetup.Configure(dbOptions, builder.ConnectionString);
            await using var context = new AppDbContext(dbOptions.Options);
            var efModel = EfSchemaReader.ReadRuntime(context);
            var snapshot = EfSchemaReader.ReadSnapshot();
            var database = await new MySqlSchemaReader(connection, builder.Database).ReadAsync();

            var comparer = new SchemaComparer();
            var modelVsDatabase = comparer.Compare(efModel, database);
            var modelWithoutMigrations = CopyWithoutMigrations(efModel);
            var snapshotWithoutMigrations = CopyWithoutMigrations(snapshot);
            var snapshotWithMigrations = CopyWithMigrations(snapshot, efModel.Migrations);
            var snapshotVsDatabase = comparer.Compare(snapshotWithMigrations, database);
            var modelVsSnapshot = comparer.Compare(modelWithoutMigrations, snapshotWithoutMigrations);
            var report = new AuditReport
            {
                GeneratedAtUtc = DateTime.UtcNow,
                ConnectionTarget = target,
                EfModel = efModel,
                Snapshot = snapshotWithMigrations,
                Database = database,
                ModelVsDatabase = modelVsDatabase,
                SnapshotVsDatabase = snapshotVsDatabase,
                ModelVsSnapshot = modelVsSnapshot,
                DatabaseSummary = SchemaComparer.Summarize(modelVsDatabase),
                SnapshotDatabaseSummary = SchemaComparer.Summarize(snapshotVsDatabase),
                SnapshotSummary = SchemaComparer.Summarize(modelVsSnapshot),
                EfTotals = SchemaTotals.From(efModel),
                SnapshotTotals = SchemaTotals.From(snapshotWithMigrations),
                DatabaseTotals = SchemaTotals.From(database)
            };
            var paths = await ReportWriter.WriteAsync(report, options.OutputDirectory);
            Console.WriteLine($"JSON_REPORT={paths.JsonPath}");
            Console.WriteLine($"MARKDOWN_REPORT={paths.MarkdownPath}");
            Console.WriteLine($"DATABASE_MATCH={report.DatabaseSummary.IsMatch}");
            Console.WriteLine($"SNAPSHOT_DATABASE_MATCH={report.SnapshotDatabaseSummary.IsMatch}");
            Console.WriteLine($"MODEL_SNAPSHOT_MATCH={report.SnapshotSummary.IsMatch}");
            return options.FailOnDifference && (!report.DatabaseSummary.IsMatch ||
                !report.SnapshotDatabaseSummary.IsMatch || !report.SnapshotSummary.IsMatch) ? 2 : 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"SCHEMA_AUDIT_FAILED={exception.Message}");
            return 1;
        }
    }

    private static SchemaDescription CopyWithoutMigrations(SchemaDescription source) => new()
    {
        Source = source.Source,
        DatabaseName = source.DatabaseName,
        DatabaseVersion = source.DatabaseVersion,
        CharacterSet = source.CharacterSet,
        Collation = source.Collation,
        Tables = source.Tables,
        Migrations = []
    };

    private static SchemaDescription CopyWithMigrations(
        SchemaDescription source, IReadOnlyList<MigrationSpec> migrations) => new()
    {
        Source = source.Source,
        DatabaseName = source.DatabaseName,
        DatabaseVersion = source.DatabaseVersion,
        CharacterSet = source.CharacterSet,
        Collation = source.Collation,
        Tables = source.Tables,
        Migrations = migrations
    };

    private static string MaskServer(string server)
    {
        if (string.IsNullOrWhiteSpace(server)) return "(empty)";
        if (server.Equals("localhost", StringComparison.OrdinalIgnoreCase) || server is "127.0.0.1" or "::1") return server;
        return server.Length <= 3 ? "***" : server[..2] + "***";
    }

    private sealed class Arguments
    {
        public string? ConnectionName { get; private init; }
        public string? DatabaseName { get; private init; }
        public string OutputDirectory { get; private init; } = Path.Combine("tools", "DatabaseSchemaAudit", "artifacts");
        public bool FailOnDifference { get; private init; }

        public static Arguments Parse(string[] args)
        {
            string? connection = null;
            string? database = null;
            string? output = null;
            var fail = false;
            for (var index = 0; index < args.Length; index++)
            {
                switch (args[index])
                {
                    case "--connection": connection = Next(args, ref index); break;
                    case "--database": database = Next(args, ref index); break;
                    case "--output": output = Next(args, ref index); break;
                    case "--fail-on-difference": fail = true; break;
                    default: throw new ArgumentException($"Unknown argument: {args[index]}");
                }
            }
            return new Arguments
            {
                ConnectionName = connection,
                DatabaseName = database,
                OutputDirectory = output ?? Path.Combine("tools", "DatabaseSchemaAudit", "artifacts"),
                FailOnDifference = fail
            };
        }

        private static string Next(string[] args, ref int index)
        {
            if (++index >= args.Length) throw new ArgumentException("Missing argument value.");
            return args[index];
        }
    }
}
