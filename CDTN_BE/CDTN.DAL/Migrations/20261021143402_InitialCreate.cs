using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CDTN.DAL.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    username = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    password_hash = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    full_name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    email = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    phone = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    role = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    is_active = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    must_change_password = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    last_login_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    password_changed_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "audit_logs",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    actor_user_id = table.Column<int>(type: "int", nullable: true),
                    action = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    entity_type = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    entity_id = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    details = table.Column<string>(type: "json", nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    created_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_logs", x => x.id);
                    table.ForeignKey(
                        name: "fk_audit_logs_users_actor_user_id",
                        column: x => x.actor_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "lecturers",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false),
                    lecturer_code = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    department = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    academic_title = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lecturers", x => x.user_id);
                    table.ForeignKey(
                        name: "fk_lecturers_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "notifications",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    type = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    title = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    content = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    link = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    is_read = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    read_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notifications", x => x.id);
                    table.ForeignKey(
                        name: "fk_notifications_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "refresh_tokens",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    token_hash = table.Column<string>(type: "char(64)", fixedLength: true, maxLength: 64, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    expires_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    revoked_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    replaced_by_token_hash = table.Column<string>(type: "char(64)", fixedLength: true, maxLength: 64, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    created_by_ip = table.Column<string>(type: "varchar(45)", maxLength: 45, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_refresh_tokens", x => x.id);
                    table.ForeignKey(
                        name: "fk_refresh_tokens_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "students",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false),
                    student_code = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    administrative_class = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    major = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    cohort = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_students", x => x.user_id);
                    table.ForeignKey(
                        name: "fk_students_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "topic_classes",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    code = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    semester = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    academic_year = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    description = table.Column<string>(type: "text", nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    main_lecturer_id = table.Column<int>(type: "int", nullable: true),
                    status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    registration_start = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    registration_end = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    min_group_size = table.Column<int>(type: "int", nullable: false),
                    max_group_size = table.Column<int>(type: "int", nullable: false),
                    allow_proposal = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    approval_policy = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    closed_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    created_by_id = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_topic_classes", x => x.id);
                    table.CheckConstraint("ck_topic_classes_max_group_size", "`max_group_size` >= `min_group_size`");
                    table.CheckConstraint("ck_topic_classes_min_group_size", "`min_group_size` >= 1");
                    table.CheckConstraint("ck_topic_classes_registration_period", "`registration_start` IS NULL OR `registration_end` IS NULL OR `registration_end` > `registration_start`");
                    table.ForeignKey(
                        name: "fk_topic_classes_lecturers_main_lecturer_id",
                        column: x => x.main_lecturer_id,
                        principalTable: "lecturers",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_topic_classes_users_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "class_students",
                columns: table => new
                {
                    class_id = table.Column<int>(type: "int", nullable: false),
                    student_id = table.Column<int>(type: "int", nullable: false),
                    added_by_id = table.Column<int>(type: "int", nullable: false),
                    added_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    removed_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    removed_by_id = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_class_students", x => new { x.class_id, x.student_id });
                    table.ForeignKey(
                        name: "fk_class_students_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_class_students_topic_classes_class_id",
                        column: x => x.class_id,
                        principalTable: "topic_classes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_class_students_users_added_by_id",
                        column: x => x.added_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_class_students_users_removed_by_id",
                        column: x => x.removed_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "lecturer_groups",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    class_id = table.Column<int>(type: "int", nullable: false),
                    name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false, collation: "utf8mb4_0900_as_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    description = table.Column<string>(type: "text", nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    is_active = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    created_by_id = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lecturer_groups", x => x.id);
                    table.UniqueConstraint("ak_lecturer_groups_id_class_id", x => new { x.id, x.class_id });
                    table.ForeignKey(
                        name: "fk_lecturer_groups_topic_classes_class_id",
                        column: x => x.class_id,
                        principalTable: "topic_classes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_lecturer_groups_users_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "student_groups",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    class_id = table.Column<int>(type: "int", nullable: false),
                    name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false, collation: "utf8mb4_0900_as_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    leader_student_id = table.Column<int>(type: "int", nullable: false),
                    status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    disbanded_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    active_name_key = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true, computedColumnSql: "IF(`status` = 'ACTIVE', `name`, NULL)", stored: true, collation: "utf8mb4_0900_as_ci")
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_groups", x => x.id);
                    table.UniqueConstraint("ak_student_groups_id_class_id", x => new { x.id, x.class_id });
                    table.ForeignKey(
                        name: "fk_student_groups_class_students_class_id_leader_student_id",
                        columns: x => new { x.class_id, x.leader_student_id },
                        principalTable: "class_students",
                        principalColumns: new[] { "class_id", "student_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_student_groups_students_leader_student_id",
                        column: x => x.leader_student_id,
                        principalTable: "students",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_student_groups_topic_classes_class_id",
                        column: x => x.class_id,
                        principalTable: "topic_classes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "lecturer_group_members",
                columns: table => new
                {
                    group_id = table.Column<int>(type: "int", nullable: false),
                    lecturer_id = table.Column<int>(type: "int", nullable: false),
                    role = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    assigned_by_id = table.Column<int>(type: "int", nullable: false),
                    assigned_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    leader_key = table.Column<int>(type: "int", nullable: true, computedColumnSql: "IF(`role` = 'LEADER', `group_id`, NULL)", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lecturer_group_members", x => new { x.group_id, x.lecturer_id });
                    table.ForeignKey(
                        name: "fk_lecturer_group_members_lecturer_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "lecturer_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_lecturer_group_members_lecturers_lecturer_id",
                        column: x => x.lecturer_id,
                        principalTable: "lecturers",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_lecturer_group_members_users_assigned_by_id",
                        column: x => x.assigned_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "topics",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    class_id = table.Column<int>(type: "int", nullable: false),
                    lecturer_group_id = table.Column<int>(type: "int", nullable: false),
                    title = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: false, collation: "utf8mb4_0900_as_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    description = table.Column<string>(type: "text", nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    requirements = table.Column<string>(type: "text", nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    expected_output = table.Column<string>(type: "text", nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    technologies = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    field = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    difficulty = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    source = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    created_by_id = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_topics", x => x.id);
                    table.UniqueConstraint("ak_topics_id_class_id", x => new { x.id, x.class_id });
                    table.UniqueConstraint("ak_topics_id_lecturer_group_id_class_id", x => new { x.id, x.lecturer_group_id, x.class_id });
                    table.ForeignKey(
                        name: "fk_topics_lecturer_groups_lecturer_group_id_class_id",
                        columns: x => new { x.lecturer_group_id, x.class_id },
                        principalTable: "lecturer_groups",
                        principalColumns: new[] { "id", "class_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_topics_users_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "student_group_invitations",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    group_id = table.Column<int>(type: "int", nullable: false),
                    class_id = table.Column<int>(type: "int", nullable: false),
                    invited_student_id = table.Column<int>(type: "int", nullable: false),
                    invited_by_id = table.Column<int>(type: "int", nullable: false),
                    status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    responded_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    pending_key = table.Column<int>(type: "int", nullable: true, computedColumnSql: "IF(`status` = 'PENDING', `invited_student_id`, NULL)", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_group_invitations", x => x.id);
                    table.ForeignKey(
                        name: "fk_student_group_invitations_class_students_class_id_invited_st",
                        columns: x => new { x.class_id, x.invited_student_id },
                        principalTable: "class_students",
                        principalColumns: new[] { "class_id", "student_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_student_group_invitations_student_groups_group_id_class_id",
                        columns: x => new { x.group_id, x.class_id },
                        principalTable: "student_groups",
                        principalColumns: new[] { "id", "class_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_student_group_invitations_students_invited_by_id",
                        column: x => x.invited_by_id,
                        principalTable: "students",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "student_group_members",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    group_id = table.Column<int>(type: "int", nullable: false),
                    class_id = table.Column<int>(type: "int", nullable: false),
                    student_id = table.Column<int>(type: "int", nullable: false),
                    joined_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    left_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    leave_reason = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    active_student_key = table.Column<int>(type: "int", nullable: true, computedColumnSql: "IF(`left_at` IS NULL, `student_id`, NULL)", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_group_members", x => x.id);
                    table.ForeignKey(
                        name: "fk_student_group_members_class_students_class_id_student_id",
                        columns: x => new { x.class_id, x.student_id },
                        principalTable: "class_students",
                        principalColumns: new[] { "class_id", "student_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_student_group_members_student_groups_group_id_class_id",
                        columns: x => new { x.group_id, x.class_id },
                        principalTable: "student_groups",
                        principalColumns: new[] { "id", "class_id" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "topic_requests",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    class_id = table.Column<int>(type: "int", nullable: false),
                    student_group_id = table.Column<int>(type: "int", nullable: false),
                    lecturer_group_id = table.Column<int>(type: "int", nullable: false),
                    type = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    topic_id = table.Column<int>(type: "int", nullable: true),
                    proposed_title = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    proposed_description = table.Column<string>(type: "text", nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    proposed_technologies = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    proposed_field = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    proposed_difficulty = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    student_note = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    submitted_by_id = table.Column<int>(type: "int", nullable: false),
                    status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    closed_reason = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    reviewed_by_id = table.Column<int>(type: "int", nullable: true),
                    review_note = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    closed_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    pending_key = table.Column<int>(type: "int", nullable: true, computedColumnSql: "IF(`status` = 'PENDING', `student_group_id`, NULL)", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_topic_requests", x => x.id);
                    table.UniqueConstraint("ak_topic_requests_id_student_group_id", x => new { x.id, x.student_group_id });
                    table.CheckConstraint("ck_topic_requests_proposal_title", "`type` <> 'PROPOSAL' OR `proposed_title` IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_topic_requests_lecturer_groups_lecturer_group_id_class_id",
                        columns: x => new { x.lecturer_group_id, x.class_id },
                        principalTable: "lecturer_groups",
                        principalColumns: new[] { "id", "class_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_topic_requests_student_groups_student_group_id_class_id",
                        columns: x => new { x.student_group_id, x.class_id },
                        principalTable: "student_groups",
                        principalColumns: new[] { "id", "class_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_topic_requests_topics_topic_id_lecturer_group_id_class_id",
                        columns: x => new { x.topic_id, x.lecturer_group_id, x.class_id },
                        principalTable: "topics",
                        principalColumns: new[] { "id", "lecturer_group_id", "class_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_topic_requests_users_reviewed_by_id",
                        column: x => x.reviewed_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_topic_requests_users_submitted_by_id",
                        column: x => x.submitted_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "topic_assignments",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    class_id = table.Column<int>(type: "int", nullable: false),
                    topic_id = table.Column<int>(type: "int", nullable: false),
                    student_group_id = table.Column<int>(type: "int", nullable: false),
                    request_id = table.Column<int>(type: "int", nullable: false),
                    assigned_by_id = table.Column<int>(type: "int", nullable: false),
                    assigned_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    progress_status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    unassigned_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    unassigned_by_id = table.Column<int>(type: "int", nullable: true),
                    unassign_reason = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    created_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    active_topic_key = table.Column<int>(type: "int", nullable: true, computedColumnSql: "IF(`unassigned_at` IS NULL, `topic_id`, NULL)", stored: true),
                    active_group_key = table.Column<int>(type: "int", nullable: true, computedColumnSql: "IF(`unassigned_at` IS NULL, `student_group_id`, NULL)", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_topic_assignments", x => x.id);
                    table.CheckConstraint("ck_topic_assignments_unassign_reason", "`unassigned_at` IS NULL OR `unassign_reason` IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_topic_assignments_student_groups_student_group_id_class_id",
                        columns: x => new { x.student_group_id, x.class_id },
                        principalTable: "student_groups",
                        principalColumns: new[] { "id", "class_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_topic_assignments_topic_requests_request_id_student_group_id",
                        columns: x => new { x.request_id, x.student_group_id },
                        principalTable: "topic_requests",
                        principalColumns: new[] { "id", "student_group_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_topic_assignments_topics_topic_id_class_id",
                        columns: x => new { x.topic_id, x.class_id },
                        principalTable: "topics",
                        principalColumns: new[] { "id", "class_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_topic_assignments_users_assigned_by_id",
                        column: x => x.assigned_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_topic_assignments_users_unassigned_by_id",
                        column: x => x.unassigned_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "progress_updates",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    assignment_id = table.Column<int>(type: "int", nullable: false),
                    status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    content = table.Column<string>(type: "text", nullable: false, collation: "utf8mb4_0900_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    created_by_id = table.Column<int>(type: "int", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_progress_updates", x => x.id);
                    table.ForeignKey(
                        name: "fk_progress_updates_topic_assignments_assignment_id",
                        column: x => x.assignment_id,
                        principalTable: "topic_assignments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_progress_updates_users_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_actor_user_id",
                table: "audit_logs",
                column: "actor_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_created_at",
                table: "audit_logs",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_entity_type_entity_id",
                table: "audit_logs",
                columns: new[] { "entity_type", "entity_id" });

            migrationBuilder.CreateIndex(
                name: "ix_class_students_added_by_id",
                table: "class_students",
                column: "added_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_class_students_removed_by_id",
                table: "class_students",
                column: "removed_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_class_students_student_id",
                table: "class_students",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "ix_lecturer_group_members_assigned_by_id",
                table: "lecturer_group_members",
                column: "assigned_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_lecturer_group_members_leader_key",
                table: "lecturer_group_members",
                column: "leader_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_lecturer_group_members_lecturer_id",
                table: "lecturer_group_members",
                column: "lecturer_id");

            migrationBuilder.CreateIndex(
                name: "ix_lecturer_groups_class_id_name",
                table: "lecturer_groups",
                columns: new[] { "class_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_lecturer_groups_created_by_id",
                table: "lecturer_groups",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_lecturers_lecturer_code",
                table: "lecturers",
                column: "lecturer_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_notifications_user_id_is_read_created_at",
                table: "notifications",
                columns: new[] { "user_id", "is_read", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_progress_updates_assignment_id_created_at",
                table: "progress_updates",
                columns: new[] { "assignment_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_progress_updates_created_by_id",
                table: "progress_updates",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_tokens_token_hash",
                table: "refresh_tokens",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_refresh_tokens_user_id",
                table: "refresh_tokens",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_student_group_invitations_class_id_invited_student_id",
                table: "student_group_invitations",
                columns: new[] { "class_id", "invited_student_id" });

            migrationBuilder.CreateIndex(
                name: "ix_student_group_invitations_group_id_class_id",
                table: "student_group_invitations",
                columns: new[] { "group_id", "class_id" });

            migrationBuilder.CreateIndex(
                name: "ix_student_group_invitations_group_id_pending_key",
                table: "student_group_invitations",
                columns: new[] { "group_id", "pending_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_student_group_invitations_invited_by_id",
                table: "student_group_invitations",
                column: "invited_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_student_group_invitations_invited_student_id_status",
                table: "student_group_invitations",
                columns: new[] { "invited_student_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_student_group_members_class_id_active_student_key",
                table: "student_group_members",
                columns: new[] { "class_id", "active_student_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_student_group_members_class_id_student_id",
                table: "student_group_members",
                columns: new[] { "class_id", "student_id" });

            migrationBuilder.CreateIndex(
                name: "ix_student_group_members_group_id_class_id",
                table: "student_group_members",
                columns: new[] { "group_id", "class_id" });

            migrationBuilder.CreateIndex(
                name: "ix_student_group_members_group_id_left_at",
                table: "student_group_members",
                columns: new[] { "group_id", "left_at" });

            migrationBuilder.CreateIndex(
                name: "ix_student_groups_class_id_active_name_key",
                table: "student_groups",
                columns: new[] { "class_id", "active_name_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_student_groups_class_id_leader_student_id",
                table: "student_groups",
                columns: new[] { "class_id", "leader_student_id" });

            migrationBuilder.CreateIndex(
                name: "ix_student_groups_leader_student_id",
                table: "student_groups",
                column: "leader_student_id");

            migrationBuilder.CreateIndex(
                name: "ix_students_student_code",
                table: "students",
                column: "student_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_topic_assignments_active_group_key",
                table: "topic_assignments",
                column: "active_group_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_topic_assignments_active_topic_key",
                table: "topic_assignments",
                column: "active_topic_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_topic_assignments_assigned_by_id",
                table: "topic_assignments",
                column: "assigned_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_topic_assignments_request_id",
                table: "topic_assignments",
                column: "request_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_topic_assignments_request_id_student_group_id",
                table: "topic_assignments",
                columns: new[] { "request_id", "student_group_id" });

            migrationBuilder.CreateIndex(
                name: "ix_topic_assignments_student_group_id_class_id",
                table: "topic_assignments",
                columns: new[] { "student_group_id", "class_id" });

            migrationBuilder.CreateIndex(
                name: "ix_topic_assignments_topic_id_class_id",
                table: "topic_assignments",
                columns: new[] { "topic_id", "class_id" });

            migrationBuilder.CreateIndex(
                name: "ix_topic_assignments_unassigned_by_id",
                table: "topic_assignments",
                column: "unassigned_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_topic_classes_code",
                table: "topic_classes",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_topic_classes_created_by_id",
                table: "topic_classes",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_topic_classes_main_lecturer_id",
                table: "topic_classes",
                column: "main_lecturer_id");

            migrationBuilder.CreateIndex(
                name: "ix_topic_classes_status",
                table: "topic_classes",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_topic_requests_lecturer_group_id_class_id",
                table: "topic_requests",
                columns: new[] { "lecturer_group_id", "class_id" });

            migrationBuilder.CreateIndex(
                name: "ix_topic_requests_lecturer_group_id_status",
                table: "topic_requests",
                columns: new[] { "lecturer_group_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_topic_requests_pending_key",
                table: "topic_requests",
                column: "pending_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_topic_requests_reviewed_by_id",
                table: "topic_requests",
                column: "reviewed_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_topic_requests_student_group_id_class_id",
                table: "topic_requests",
                columns: new[] { "student_group_id", "class_id" });

            migrationBuilder.CreateIndex(
                name: "ix_topic_requests_submitted_by_id",
                table: "topic_requests",
                column: "submitted_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_topic_requests_topic_id_lecturer_group_id_class_id",
                table: "topic_requests",
                columns: new[] { "topic_id", "lecturer_group_id", "class_id" });

            migrationBuilder.CreateIndex(
                name: "ix_topic_requests_topic_id_status",
                table: "topic_requests",
                columns: new[] { "topic_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_topics_class_id_status",
                table: "topics",
                columns: new[] { "class_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_topics_created_by_id",
                table: "topics",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_topics_lecturer_group_id_class_id",
                table: "topics",
                columns: new[] { "lecturer_group_id", "class_id" });

            migrationBuilder.CreateIndex(
                name: "ix_topics_lecturer_group_id_title",
                table: "topics",
                columns: new[] { "lecturer_group_id", "title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_email",
                table: "users",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_role",
                table: "users",
                column: "role");

            migrationBuilder.CreateIndex(
                name: "ix_users_username",
                table: "users",
                column: "username",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_logs");

            migrationBuilder.DropTable(
                name: "lecturer_group_members");

            migrationBuilder.DropTable(
                name: "notifications");

            migrationBuilder.DropTable(
                name: "progress_updates");

            migrationBuilder.DropTable(
                name: "refresh_tokens");

            migrationBuilder.DropTable(
                name: "student_group_invitations");

            migrationBuilder.DropTable(
                name: "student_group_members");

            migrationBuilder.DropTable(
                name: "topic_assignments");

            migrationBuilder.DropTable(
                name: "topic_requests");

            migrationBuilder.DropTable(
                name: "student_groups");

            migrationBuilder.DropTable(
                name: "topics");

            migrationBuilder.DropTable(
                name: "class_students");

            migrationBuilder.DropTable(
                name: "lecturer_groups");

            migrationBuilder.DropTable(
                name: "students");

            migrationBuilder.DropTable(
                name: "topic_classes");

            migrationBuilder.DropTable(
                name: "lecturers");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
