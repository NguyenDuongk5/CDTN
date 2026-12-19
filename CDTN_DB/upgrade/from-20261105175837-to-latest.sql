START TRANSACTION;

ALTER TABLE `topic_assignments` DROP FOREIGN KEY `fk_topic_assignments_topic_requests_request_id_student_group_id`;

ALTER TABLE `topic_requests` DROP KEY `ak_topic_requests_id_student_group_id`;

ALTER TABLE `topic_assignments` DROP INDEX `ix_topic_assignments_request_id_student_group_id`;

ALTER TABLE `topic_requests` MODIFY COLUMN `student_group_id` int NULL;

ALTER TABLE `topic_assignments` ADD CONSTRAINT `fk_topic_assignments_topic_requests_request_id` FOREIGN KEY (`request_id`) REFERENCES `topic_requests` (`id`) ON DELETE RESTRICT;

INSERT INTO `__EFMigrationsHistory` (`migration_id`, `product_version`)
VALUES ('20261106070554_AllowTopicRequestWithoutGroup', '8.0.32');

COMMIT;

START TRANSACTION;

ALTER TABLE `topic_requests` ADD `proposed_objective` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL;

INSERT INTO `__EFMigrationsHistory` (`migration_id`, `product_version`)
VALUES ('20261106072831_AddProposalObjective', '8.0.32');

COMMIT;

START TRANSACTION;

ALTER TABLE `topic_classes` ADD `reservation_duration_hours` int NULL;

ALTER TABLE `topic_assignments` ADD `reservation_expires_at` datetime(6) NULL;

ALTER TABLE `topic_classes` ADD CONSTRAINT `ck_topic_classes_reservation_duration` CHECK (`reservation_duration_hours` IS NULL OR (`reservation_duration_hours` >= 1 AND `reservation_duration_hours` <= 2160));

CREATE INDEX `ix_topic_assignments_reservation_expires_at_unassigned_at_progr` ON `topic_assignments` (`reservation_expires_at`, `unassigned_at`, `progress_status`);

INSERT INTO `__EFMigrationsHistory` (`migration_id`, `product_version`)
VALUES ('20261112150304_AddReservationDeadlines', '8.0.32');

COMMIT;

START TRANSACTION;

ALTER TABLE `topic_assignments` ADD `reservation_reminded_for_expires_at` datetime(6) NULL;

CREATE INDEX `ix_topic_assignments_reservation_expires_at_reservation_reminde` ON `topic_assignments` (`reservation_expires_at`, `reservation_reminded_for_expires_at`, `unassigned_at`, `progress_status`);

INSERT INTO `__EFMigrationsHistory` (`migration_id`, `product_version`)
VALUES ('20261116083055_AddReservationReminderMarker', '8.0.32');

COMMIT;

