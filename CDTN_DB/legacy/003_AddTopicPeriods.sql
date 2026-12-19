START TRANSACTION;

CREATE TABLE `topic_periods` (
    `id` int NOT NULL AUTO_INCREMENT,
    `name` varchar(200) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_as_ci NOT NULL,
    `description` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
    `owner_id` int NOT NULL,
    `is_public` tinyint(1) NOT NULL,
    `faculty_id` int NULL,
    `max_member` int NOT NULL,
    `status` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
    `allow_proposal` tinyint(1) NOT NULL,
    `start_date` datetime(6) NOT NULL,
    `end_date` datetime(6) NOT NULL,
    `created_at` datetime(6) NOT NULL,
    `updated_at` datetime(6) NOT NULL,
    CONSTRAINT `pk_topic_periods` PRIMARY KEY (`id`),
    CONSTRAINT `ck_topic_periods_dates` CHECK (`end_date` > `start_date`),
    CONSTRAINT `ck_topic_periods_max_member` CHECK (`max_member` >= 1),
    CONSTRAINT `fk_topic_periods_faculties_faculty_id` FOREIGN KEY (`faculty_id`) REFERENCES `faculties` (`id`) ON DELETE RESTRICT,
    CONSTRAINT `fk_topic_periods_users_owner_id` FOREIGN KEY (`owner_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE `period_members` (
    `id` int NOT NULL AUTO_INCREMENT,
    `period_id` int NOT NULL,
    `user_id` int NOT NULL,
    `member_role` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
    `status` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
    `join_date` datetime(6) NOT NULL,
    `leave_date` datetime(6) NULL,
    CONSTRAINT `pk_period_members` PRIMARY KEY (`id`),
    CONSTRAINT `fk_period_members_topic_periods_period_id` FOREIGN KEY (`period_id`) REFERENCES `topic_periods` (`id`) ON DELETE RESTRICT,
    CONSTRAINT `fk_period_members_users_user_id` FOREIGN KEY (`user_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE UNIQUE INDEX `ix_period_members_period_id_user_id` ON `period_members` (`period_id`, `user_id`);

CREATE INDEX `ix_period_members_user_id_status` ON `period_members` (`user_id`, `status`);

CREATE INDEX `ix_topic_periods_faculty_id` ON `topic_periods` (`faculty_id`);

CREATE INDEX `ix_topic_periods_owner_id` ON `topic_periods` (`owner_id`);

CREATE INDEX `ix_topic_periods_status_end_date` ON `topic_periods` (`status`, `end_date`);

INSERT INTO `__EFMigrationsHistory` (`migration_id`, `product_version`)
VALUES ('20261101161241_AddTopicPeriods', '8.0.32');

COMMIT;


