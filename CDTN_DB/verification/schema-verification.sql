-- Read-only high-level verification for the latest CDTN schema.
-- Counts exclude __EFMigrationsHistory where applicable, matching DatabaseSchemaAudit.
-- Exact names, column definitions and logical expressions must also be checked by
-- CDTN_BE/tools/DatabaseSchemaAudit; counts alone cannot prove schema equivalence.

SELECT DATABASE() AS selected_database,
       VERSION() AS mysql_version,
       s.DEFAULT_CHARACTER_SET_NAME AS database_charset,
       s.DEFAULT_COLLATION_NAME AS database_collation
FROM information_schema.SCHEMATA s
WHERE s.SCHEMA_NAME = DATABASE();

SELECT metric, expected_value, actual_value,
       CASE WHEN expected_value = actual_value THEN 'MATCH' ELSE 'DIFFERENT' END AS result
FROM (
    SELECT 'tables' AS metric, 20 AS expected_value,
           (SELECT COUNT(*) FROM information_schema.TABLES
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_TYPE = 'BASE TABLE'
              AND TABLE_NAME <> '__EFMigrationsHistory') AS actual_value
    UNION ALL
    SELECT 'columns', 206,
           (SELECT COUNT(*) FROM information_schema.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME <> '__EFMigrationsHistory')
    UNION ALL
    SELECT 'primary_keys', 20,
           (SELECT COUNT(*) FROM information_schema.TABLE_CONSTRAINTS
            WHERE CONSTRAINT_SCHEMA = DATABASE() AND CONSTRAINT_TYPE = 'PRIMARY KEY')
    UNION ALL
    SELECT 'foreign_keys', 45,
           (SELECT COUNT(*) FROM information_schema.TABLE_CONSTRAINTS
            WHERE CONSTRAINT_SCHEMA = DATABASE() AND CONSTRAINT_TYPE = 'FOREIGN KEY')
    UNION ALL
    SELECT 'indexes_excluding_primary', 73,
           (SELECT COUNT(*) FROM (
                SELECT TABLE_NAME, INDEX_NAME
                FROM information_schema.STATISTICS
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME <> '__EFMigrationsHistory'
                  AND INDEX_NAME <> 'PRIMARY'
                GROUP BY TABLE_NAME, INDEX_NAME
            ) index_list)
    UNION ALL
    SELECT 'unique_indexes_excluding_primary', 24,
           (SELECT COUNT(*) FROM (
                SELECT TABLE_NAME, INDEX_NAME
                FROM information_schema.STATISTICS
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME <> '__EFMigrationsHistory'
                  AND INDEX_NAME <> 'PRIMARY' AND NON_UNIQUE = 0
                GROUP BY TABLE_NAME, INDEX_NAME
            ) unique_index_list)
    UNION ALL
    SELECT 'check_constraints', 8,
           (SELECT COUNT(*) FROM information_schema.TABLE_CONSTRAINTS
            WHERE CONSTRAINT_SCHEMA = DATABASE() AND CONSTRAINT_TYPE = 'CHECK')
    UNION ALL
    SELECT 'generated_columns', 7,
           (SELECT COUNT(*) FROM information_schema.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME <> '__EFMigrationsHistory'
              AND GENERATION_EXPRESSION IS NOT NULL AND GENERATION_EXPRESSION <> '')
    UNION ALL
    SELECT 'applied_migrations', 9,
           (SELECT COUNT(*) FROM `__EFMigrationsHistory`)
) totals
ORDER BY metric;

SELECT TABLE_NAME, ENGINE, TABLE_COLLATION, TABLE_COMMENT
FROM information_schema.TABLES
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_TYPE = 'BASE TABLE'
  AND TABLE_NAME <> '__EFMigrationsHistory'
ORDER BY TABLE_NAME;

SELECT ENGINE, COUNT(*) AS table_count
FROM information_schema.TABLES
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_TYPE = 'BASE TABLE'
  AND TABLE_NAME <> '__EFMigrationsHistory'
GROUP BY ENGINE
ORDER BY ENGINE;

SELECT TABLE_COLLATION, COUNT(*) AS table_count
FROM information_schema.TABLES
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_TYPE = 'BASE TABLE'
  AND TABLE_NAME <> '__EFMigrationsHistory'
GROUP BY TABLE_COLLATION
ORDER BY TABLE_COLLATION;

SELECT COLLATION_NAME, COUNT(*) AS column_count
FROM information_schema.COLUMNS
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME <> '__EFMigrationsHistory'
  AND COLLATION_NAME IS NOT NULL
GROUP BY COLLATION_NAME
ORDER BY COLLATION_NAME;
