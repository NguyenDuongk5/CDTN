-- Read-only migration status for MySQL 8.0.41.
-- Run against the intended CDTN database. This script does not create the history table.
-- If history_table_exists = 0, stop: the database is not tracked by EF Migrations.

SELECT DATABASE() AS selected_database;

SELECT COUNT(*) AS history_table_exists
FROM information_schema.TABLES
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME = '__EFMigrationsHistory';

SELECT migration_id, product_version
FROM `__EFMigrationsHistory`
ORDER BY migration_id;

WITH expected_migrations AS (
    SELECT 1 AS migration_order, '20261021143402_InitialCreate' AS migration_id, '8.0.32' AS product_version
    UNION ALL SELECT 2, '20261101154649_AddFaculties', '8.0.32'
    UNION ALL SELECT 3, '20261101161241_AddTopicPeriods', '8.0.32'
    UNION ALL SELECT 4, '20261103102831_AddTopicClassFaculty', '8.0.32'
    UNION ALL SELECT 5, '20261105175837_AddTopicDetails', '8.0.32'
    UNION ALL SELECT 6, '20261106070554_AllowTopicRequestWithoutGroup', '8.0.32'
    UNION ALL SELECT 7, '20261106072831_AddProposalObjective', '8.0.32'
    UNION ALL SELECT 8, '20261112150304_AddReservationDeadlines', '8.0.32'
    UNION ALL SELECT 9, '20261116083055_AddReservationReminderMarker', '8.0.32'
)
SELECT e.migration_order,
       e.migration_id,
       e.product_version AS expected_product_version,
       h.product_version AS applied_product_version,
       CASE
           WHEN h.migration_id IS NULL THEN 'MISSING'
           WHEN h.product_version <> e.product_version THEN 'VERSION_DIFFERENT'
           ELSE 'APPLIED'
       END AS migration_status
FROM expected_migrations e
LEFT JOIN `__EFMigrationsHistory` h ON h.migration_id = e.migration_id
ORDER BY e.migration_order;

WITH expected_migrations AS (
    SELECT '20261021143402_InitialCreate' AS migration_id
    UNION ALL SELECT '20261101154649_AddFaculties'
    UNION ALL SELECT '20261101161241_AddTopicPeriods'
    UNION ALL SELECT '20261103102831_AddTopicClassFaculty'
    UNION ALL SELECT '20261105175837_AddTopicDetails'
    UNION ALL SELECT '20261106070554_AllowTopicRequestWithoutGroup'
    UNION ALL SELECT '20261106072831_AddProposalObjective'
    UNION ALL SELECT '20261112150304_AddReservationDeadlines'
    UNION ALL SELECT '20261116083055_AddReservationReminderMarker'
)
SELECT COUNT(*) AS expected_count,
       SUM(CASE WHEN h.migration_id IS NOT NULL THEN 1 ELSE 0 END) AS applied_expected_count,
       SUM(CASE WHEN h.migration_id IS NULL THEN 1 ELSE 0 END) AS missing_count
FROM expected_migrations e
LEFT JOIN `__EFMigrationsHistory` h ON h.migration_id = e.migration_id;

WITH expected_migrations AS (
    SELECT '20261021143402_InitialCreate' AS migration_id
    UNION ALL SELECT '20261101154649_AddFaculties'
    UNION ALL SELECT '20261101161241_AddTopicPeriods'
    UNION ALL SELECT '20261103102831_AddTopicClassFaculty'
    UNION ALL SELECT '20261105175837_AddTopicDetails'
    UNION ALL SELECT '20261106070554_AllowTopicRequestWithoutGroup'
    UNION ALL SELECT '20261106072831_AddProposalObjective'
    UNION ALL SELECT '20261112150304_AddReservationDeadlines'
    UNION ALL SELECT '20261116083055_AddReservationReminderMarker'
)
SELECT h.migration_id, h.product_version, 'EXTRA' AS migration_status
FROM `__EFMigrationsHistory` h
LEFT JOIN expected_migrations e ON e.migration_id = h.migration_id
WHERE e.migration_id IS NULL
ORDER BY h.migration_id;
