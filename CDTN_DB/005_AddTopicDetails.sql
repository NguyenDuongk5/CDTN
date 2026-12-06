START TRANSACTION;

ALTER TABLE `topics` ADD `code` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_as_ci NULL;

ALTER TABLE `topics` ADD `max_member` int NULL;

ALTER TABLE `topics` ADD `objective` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL;

ALTER TABLE `topics` ADD `registration_end` datetime(6) NULL;

ALTER TABLE `topics` ADD `registration_start` datetime(6) NULL;

ALTER TABLE `topics` ADD `registration_status` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL;

ALTER TABLE `topics` ADD `supervisor_lecturer_id` int NULL;

CREATE UNIQUE INDEX `ix_topics_code` ON `topics` (`code`);

CREATE INDEX `ix_topics_supervisor_lecturer_id` ON `topics` (`supervisor_lecturer_id`);

ALTER TABLE `topics` ADD CONSTRAINT `fk_topics_lecturers_supervisor_lecturer_id` FOREIGN KEY (`supervisor_lecturer_id`) REFERENCES `lecturers` (`user_id`) ON DELETE RESTRICT;

INSERT INTO `__EFMigrationsHistory` (`migration_id`, `product_version`)
VALUES ('20261105175837_AddTopicDetails', '8.0.32');

COMMIT;

