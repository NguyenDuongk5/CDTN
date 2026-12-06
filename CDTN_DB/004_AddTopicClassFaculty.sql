START TRANSACTION;

ALTER TABLE `topic_classes` ADD `faculty_id` int NULL;

CREATE INDEX `ix_topic_classes_faculty_id` ON `topic_classes` (`faculty_id`);

ALTER TABLE `topic_classes` ADD CONSTRAINT `fk_topic_classes_faculties_faculty_id` FOREIGN KEY (`faculty_id`) REFERENCES `faculties` (`id`) ON DELETE RESTRICT;

INSERT INTO `__EFMigrationsHistory` (`migration_id`, `product_version`)
VALUES ('20261103102831_AddTopicClassFaculty', '8.0.32');

COMMIT;

