using DatabaseSchemaAudit;

namespace DatabaseSchemaAudit.Tests;

public sealed class SchemaComparerTests
{
    private readonly SchemaComparer comparer = new();

    [Fact]
    public void Equivalent_store_types_are_a_match()
    {
        var differences = Compare(Column("created_at", "datetime(0)"), Column("created_at", "datetime"));
        Assert.Contains(differences, x => x.Path.EndsWith("created_at.type") && x.Kind == DifferenceKind.Match);
    }

    [Fact]
    public void Different_nullability_is_reported()
    {
        var differences = Compare(Column("name", "varchar(100)", nullable: false), Column("name", "varchar(100)", nullable: true));
        AssertDifference(differences, "name.nullable");
    }

    [Fact]
    public void Different_max_length_is_reported()
    {
        var differences = Compare(Column("name", "varchar(100)", maxLength: 100), Column("name", "varchar(120)", maxLength: 120));
        AssertDifference(differences, "name.maxLength");
    }

    [Fact]
    public void Missing_index_is_reported()
    {
        var expected = Schema(indexes: new Dictionary<string, IndexSpec>
        {
            ["ix_users_name"] = new("ix_users_name", ["name"], false)
        });
        var differences = comparer.Compare(expected, Schema());
        Assert.Contains(differences, x => x.Kind == DifferenceKind.Missing && x.Path.EndsWith("ix_users_name"));
    }

    [Fact]
    public void Wrong_index_uniqueness_is_reported()
    {
        var expected = Schema(indexes: new Dictionary<string, IndexSpec>
        {
            ["ux_users_name"] = new("ux_users_name", ["name"], true)
        });
        var actual = Schema(indexes: new Dictionary<string, IndexSpec>
        {
            ["ux_users_name"] = new("ux_users_name", ["name"], false)
        });
        AssertDifference(comparer.Compare(expected, actual), "ux_users_name.unique");
    }

    [Fact]
    public void Wrong_foreign_key_target_and_delete_action_are_reported()
    {
        var expected = Schema(foreignKeys: new Dictionary<string, ForeignKeySpec>
        {
            ["fk_users_faculty"] = new("fk_users_faculty", ["faculty_id"], "faculties", ["id"], "RESTRICT", null)
        });
        var actual = Schema(foreignKeys: new Dictionary<string, ForeignKeySpec>
        {
            ["fk_users_faculty"] = new("fk_users_faculty", ["faculty_id"], "departments", ["id"], "CASCADE", "RESTRICT")
        });
        var differences = comparer.Compare(expected, actual);
        AssertDifference(differences, "fk_users_faculty.principalTable");
        AssertDifference(differences, "fk_users_faculty.onDelete");
    }

    [Fact]
    public void Missing_generated_configuration_is_reported()
    {
        var expected = Column("active_key", "int", generated: "if(`left_at` is null, `student_id`, null)", stored: true);
        var actual = Column("active_key", "int");
        AssertDifference(Compare(expected, actual), "active_key.generated");
    }

    [Fact]
    public void Missing_generated_column_is_reported()
    {
        var expected = Schema(columns: new Dictionary<string, ColumnSpec>
        {
            ["active_key"] = Column("active_key", "int", generated: "if(left_at is null, student_id, null)", stored: true)
        });
        var differences = comparer.Compare(expected, Schema());
        Assert.Contains(differences, x => x.Kind == DifferenceKind.Missing && x.Path.EndsWith("active_key"));
    }

    [Fact]
    public void Different_generated_expression_is_reported()
    {
        var expected = Column("active_key", "int", generated: "if(left_at is null, student_id, null)", stored: true);
        var actual = Column("active_key", "int", generated: "if(removed_at is null, student_id, null)", stored: true);
        AssertDifference(Compare(expected, actual), "active_key.generated");
    }

    [Fact]
    public void Missing_check_constraint_is_reported()
    {
        var expected = Schema(checks: new Dictionary<string, CheckSpec>
        {
            ["ck_users_role"] = new("ck_users_role", "role in ('ADMIN','STUDENT')")
        });
        var differences = comparer.Compare(expected, Schema());
        Assert.Contains(differences, x => x.Kind == DifferenceKind.Missing && x.Path.EndsWith("ck_users_role"));
    }

    [Fact]
    public void Missing_migration_is_reported()
    {
        var expected = Schema(migrations: [new("20261116083055_AddReservationReminderMarker", "8.0.32")]);
        var differences = comparer.Compare(expected, Schema());
        Assert.Contains(differences, x => x.Kind == DifferenceKind.Missing && x.Component == "MIGRATION");
    }

    private IReadOnlyList<SchemaDifference> Compare(ColumnSpec expected, ColumnSpec actual) =>
        comparer.Compare(Schema(columns: new Dictionary<string, ColumnSpec> { [expected.Name] = expected }),
            Schema(columns: new Dictionary<string, ColumnSpec> { [actual.Name] = actual }));

    private static ColumnSpec Column(string name, string type, bool nullable = false, long? maxLength = null,
        string? generated = null, bool? stored = null) =>
        new(name, type, nullable, null, null, type.StartsWith("varchar") ? "utf8mb4" : null,
            type.StartsWith("varchar") ? "utf8mb4_0900_ai_ci" : null, generated, stored, maxLength);

    private static SchemaDescription Schema(
        IReadOnlyDictionary<string, ColumnSpec>? columns = null,
        IReadOnlyDictionary<string, IndexSpec>? indexes = null,
        IReadOnlyDictionary<string, ForeignKeySpec>? foreignKeys = null,
        IReadOnlyDictionary<string, CheckSpec>? checks = null,
        IReadOnlyList<MigrationSpec>? migrations = null)
    {
        var table = new TableSpec("users", null, null, null,
            columns ?? new Dictionary<string, ColumnSpec>(), null,
            indexes ?? new Dictionary<string, IndexSpec>(),
            foreignKeys ?? new Dictionary<string, ForeignKeySpec>(),
            checks ?? new Dictionary<string, CheckSpec>());
        return new SchemaDescription
        {
            Tables = new Dictionary<string, TableSpec> { [table.Name] = table },
            Migrations = migrations ?? []
        };
    }

    private static void AssertDifference(IEnumerable<SchemaDifference> differences, string pathSuffix) =>
        Assert.Contains(differences, x => x.Kind == DifferenceKind.Different && x.Path.EndsWith(pathSuffix));
}
