START TRANSACTION;

ALTER TABLE `users` ADD `faculty_id` int NULL;

CREATE TABLE `faculties` (
    `id` int NOT NULL AUTO_INCREMENT,
    `code` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_as_ci NOT NULL,
    `name` varchar(150) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_as_ci NOT NULL,
    `created_at` datetime(6) NOT NULL,
    `updated_at` datetime(6) NOT NULL,
    CONSTRAINT `pk_faculties` PRIMARY KEY (`id`)
) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE INDEX `ix_users_faculty_id` ON `users` (`faculty_id`);

CREATE UNIQUE INDEX `ix_faculties_code` ON `faculties` (`code`);

CREATE UNIQUE INDEX `ix_faculties_name` ON `faculties` (`name`);

ALTER TABLE `users` ADD CONSTRAINT `fk_users_faculties_faculty_id` FOREIGN KEY (`faculty_id`) REFERENCES `faculties` (`id`) ON DELETE RESTRICT;

INSERT INTO `__EFMigrationsHistory` (`migration_id`, `product_version`)
VALUES ('20261101154649_AddFaculties', '8.0.32');

COMMIT;

