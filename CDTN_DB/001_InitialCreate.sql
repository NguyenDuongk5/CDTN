USE `cdtn`;

CREATE TABLE IF NOT EXISTS `__EFMigrationsHistory` (
    `migration_id` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `product_version` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `pk___ef_migrations_history` PRIMARY KEY (`migration_id`)
) CHARACTER SET=utf8mb4;

START TRANSACTION;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    ALTER DATABASE CHARACTER SET utf8mb4;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `users` (
        `id` int NOT NULL AUTO_INCREMENT,
        `username` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `password_hash` varchar(100) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `full_name` varchar(150) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `email` varchar(150) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `phone` varchar(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `role` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `is_active` tinyint(1) NOT NULL,
        `must_change_password` tinyint(1) NOT NULL,
        `last_login_at` datetime(6) NULL,
        `password_changed_at` datetime(6) NULL,
        `created_at` datetime(6) NOT NULL,
        `updated_at` datetime(6) NOT NULL,
        CONSTRAINT `pk_users` PRIMARY KEY (`id`)
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `audit_logs` (
        `id` bigint NOT NULL AUTO_INCREMENT,
        `actor_user_id` int NULL,
        `action` varchar(100) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `entity_type` varchar(100) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `entity_id` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `details` json NULL,
        `created_at` datetime(6) NOT NULL,
        CONSTRAINT `pk_audit_logs` PRIMARY KEY (`id`),
        CONSTRAINT `fk_audit_logs_users_actor_user_id` FOREIGN KEY (`actor_user_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `lecturers` (
        `user_id` int NOT NULL,
        `lecturer_code` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `department` varchar(150) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `academic_title` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        CONSTRAINT `pk_lecturers` PRIMARY KEY (`user_id`),
        CONSTRAINT `fk_lecturers_users_user_id` FOREIGN KEY (`user_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `notifications` (
        `id` int NOT NULL AUTO_INCREMENT,
        `user_id` int NOT NULL,
        `type` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `title` varchar(200) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `content` varchar(2000) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `link` varchar(300) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `is_read` tinyint(1) NOT NULL,
        `read_at` datetime(6) NULL,
        `created_at` datetime(6) NOT NULL,
        CONSTRAINT `pk_notifications` PRIMARY KEY (`id`),
        CONSTRAINT `fk_notifications_users_user_id` FOREIGN KEY (`user_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `refresh_tokens` (
        `id` int NOT NULL AUTO_INCREMENT,
        `user_id` int NOT NULL,
        `token_hash` char(64) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `expires_at` datetime(6) NOT NULL,
        `created_at` datetime(6) NOT NULL,
        `revoked_at` datetime(6) NULL,
        `replaced_by_token_hash` char(64) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `created_by_ip` varchar(45) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        CONSTRAINT `pk_refresh_tokens` PRIMARY KEY (`id`),
        CONSTRAINT `fk_refresh_tokens_users_user_id` FOREIGN KEY (`user_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `students` (
        `user_id` int NOT NULL,
        `student_code` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `administrative_class` varchar(50) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `major` varchar(150) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `cohort` varchar(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        CONSTRAINT `pk_students` PRIMARY KEY (`user_id`),
        CONSTRAINT `fk_students_users_user_id` FOREIGN KEY (`user_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `topic_classes` (
        `id` int NOT NULL AUTO_INCREMENT,
        `code` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `name` varchar(200) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `semester` varchar(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `academic_year` varchar(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `description` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `main_lecturer_id` int NULL,
        `status` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `registration_start` datetime(6) NULL,
        `registration_end` datetime(6) NULL,
        `min_group_size` int NOT NULL,
        `max_group_size` int NOT NULL,
        `allow_proposal` tinyint(1) NOT NULL,
        `approval_policy` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `closed_at` datetime(6) NULL,
        `created_by_id` int NOT NULL,
        `created_at` datetime(6) NOT NULL,
        `updated_at` datetime(6) NOT NULL,
        CONSTRAINT `pk_topic_classes` PRIMARY KEY (`id`),
        CONSTRAINT `ck_topic_classes_max_group_size` CHECK (`max_group_size` >= `min_group_size`),
        CONSTRAINT `ck_topic_classes_min_group_size` CHECK (`min_group_size` >= 1),
        CONSTRAINT `ck_topic_classes_registration_period` CHECK (`registration_start` IS NULL OR `registration_end` IS NULL OR `registration_end` > `registration_start`),
        CONSTRAINT `fk_topic_classes_lecturers_main_lecturer_id` FOREIGN KEY (`main_lecturer_id`) REFERENCES `lecturers` (`user_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_topic_classes_users_created_by_id` FOREIGN KEY (`created_by_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `class_students` (
        `class_id` int NOT NULL,
        `student_id` int NOT NULL,
        `added_by_id` int NOT NULL,
        `added_at` datetime(6) NOT NULL,
        `removed_at` datetime(6) NULL,
        `removed_by_id` int NULL,
        CONSTRAINT `pk_class_students` PRIMARY KEY (`class_id`, `student_id`),
        CONSTRAINT `fk_class_students_students_student_id` FOREIGN KEY (`student_id`) REFERENCES `students` (`user_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_class_students_topic_classes_class_id` FOREIGN KEY (`class_id`) REFERENCES `topic_classes` (`id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_class_students_users_added_by_id` FOREIGN KEY (`added_by_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_class_students_users_removed_by_id` FOREIGN KEY (`removed_by_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `lecturer_groups` (
        `id` int NOT NULL AUTO_INCREMENT,
        `class_id` int NOT NULL,
        `name` varchar(150) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_as_ci NOT NULL,
        `description` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `is_active` tinyint(1) NOT NULL,
        `created_by_id` int NOT NULL,
        `created_at` datetime(6) NOT NULL,
        `updated_at` datetime(6) NOT NULL,
        CONSTRAINT `pk_lecturer_groups` PRIMARY KEY (`id`),
        CONSTRAINT `ak_lecturer_groups_id_class_id` UNIQUE (`id`, `class_id`),
        CONSTRAINT `fk_lecturer_groups_topic_classes_class_id` FOREIGN KEY (`class_id`) REFERENCES `topic_classes` (`id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_lecturer_groups_users_created_by_id` FOREIGN KEY (`created_by_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `student_groups` (
        `id` int NOT NULL AUTO_INCREMENT,
        `class_id` int NOT NULL,
        `name` varchar(150) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_as_ci NOT NULL,
        `leader_student_id` int NOT NULL,
        `status` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `disbanded_at` datetime(6) NULL,
        `created_at` datetime(6) NOT NULL,
        `updated_at` datetime(6) NOT NULL,
        `active_name_key` varchar(150) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_as_ci AS (IF(`status` = 'ACTIVE', `name`, NULL)) STORED NULL,
        CONSTRAINT `pk_student_groups` PRIMARY KEY (`id`),
        CONSTRAINT `ak_student_groups_id_class_id` UNIQUE (`id`, `class_id`),
        CONSTRAINT `fk_student_groups_class_students_class_id_leader_student_id` FOREIGN KEY (`class_id`, `leader_student_id`) REFERENCES `class_students` (`class_id`, `student_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_student_groups_students_leader_student_id` FOREIGN KEY (`leader_student_id`) REFERENCES `students` (`user_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_student_groups_topic_classes_class_id` FOREIGN KEY (`class_id`) REFERENCES `topic_classes` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `lecturer_group_members` (
        `group_id` int NOT NULL,
        `lecturer_id` int NOT NULL,
        `role` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `assigned_by_id` int NOT NULL,
        `assigned_at` datetime(6) NOT NULL,
        `leader_key` int AS (IF(`role` = 'LEADER', `group_id`, NULL)) STORED NULL,
        CONSTRAINT `pk_lecturer_group_members` PRIMARY KEY (`group_id`, `lecturer_id`),
        CONSTRAINT `fk_lecturer_group_members_lecturer_groups_group_id` FOREIGN KEY (`group_id`) REFERENCES `lecturer_groups` (`id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_lecturer_group_members_lecturers_lecturer_id` FOREIGN KEY (`lecturer_id`) REFERENCES `lecturers` (`user_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_lecturer_group_members_users_assigned_by_id` FOREIGN KEY (`assigned_by_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `topics` (
        `id` int NOT NULL AUTO_INCREMENT,
        `class_id` int NOT NULL,
        `lecturer_group_id` int NOT NULL,
        `title` varchar(300) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_as_ci NOT NULL,
        `description` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `requirements` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `expected_output` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `technologies` varchar(500) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `field` varchar(150) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `difficulty` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `source` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `status` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `created_by_id` int NOT NULL,
        `created_at` datetime(6) NOT NULL,
        `updated_at` datetime(6) NOT NULL,
        CONSTRAINT `pk_topics` PRIMARY KEY (`id`),
        CONSTRAINT `ak_topics_id_class_id` UNIQUE (`id`, `class_id`),
        CONSTRAINT `ak_topics_id_lecturer_group_id_class_id` UNIQUE (`id`, `lecturer_group_id`, `class_id`),
        CONSTRAINT `fk_topics_lecturer_groups_lecturer_group_id_class_id` FOREIGN KEY (`lecturer_group_id`, `class_id`) REFERENCES `lecturer_groups` (`id`, `class_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_topics_users_created_by_id` FOREIGN KEY (`created_by_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `student_group_invitations` (
        `id` int NOT NULL AUTO_INCREMENT,
        `group_id` int NOT NULL,
        `class_id` int NOT NULL,
        `invited_student_id` int NOT NULL,
        `invited_by_id` int NOT NULL,
        `status` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `responded_at` datetime(6) NULL,
        `created_at` datetime(6) NOT NULL,
        `updated_at` datetime(6) NOT NULL,
        `pending_key` int AS (IF(`status` = 'PENDING', `invited_student_id`, NULL)) STORED NULL,
        CONSTRAINT `pk_student_group_invitations` PRIMARY KEY (`id`),
        CONSTRAINT `fk_student_group_invitations_class_students_class_id_invited_st` FOREIGN KEY (`class_id`, `invited_student_id`) REFERENCES `class_students` (`class_id`, `student_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_student_group_invitations_student_groups_group_id_class_id` FOREIGN KEY (`group_id`, `class_id`) REFERENCES `student_groups` (`id`, `class_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_student_group_invitations_students_invited_by_id` FOREIGN KEY (`invited_by_id`) REFERENCES `students` (`user_id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `student_group_members` (
        `id` int NOT NULL AUTO_INCREMENT,
        `group_id` int NOT NULL,
        `class_id` int NOT NULL,
        `student_id` int NOT NULL,
        `joined_at` datetime(6) NOT NULL,
        `left_at` datetime(6) NULL,
        `leave_reason` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `active_student_key` int AS (IF(`left_at` IS NULL, `student_id`, NULL)) STORED NULL,
        CONSTRAINT `pk_student_group_members` PRIMARY KEY (`id`),
        CONSTRAINT `fk_student_group_members_class_students_class_id_student_id` FOREIGN KEY (`class_id`, `student_id`) REFERENCES `class_students` (`class_id`, `student_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_student_group_members_student_groups_group_id_class_id` FOREIGN KEY (`group_id`, `class_id`) REFERENCES `student_groups` (`id`, `class_id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `topic_requests` (
        `id` int NOT NULL AUTO_INCREMENT,
        `class_id` int NOT NULL,
        `student_group_id` int NOT NULL,
        `lecturer_group_id` int NOT NULL,
        `type` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `topic_id` int NULL,
        `proposed_title` varchar(300) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `proposed_description` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `proposed_technologies` varchar(500) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `proposed_field` varchar(150) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `proposed_difficulty` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `student_note` varchar(1000) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `submitted_by_id` int NOT NULL,
        `status` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `closed_reason` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `reviewed_by_id` int NULL,
        `review_note` varchar(1000) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `closed_at` datetime(6) NULL,
        `created_at` datetime(6) NOT NULL,
        `updated_at` datetime(6) NOT NULL,
        `pending_key` int AS (IF(`status` = 'PENDING', `student_group_id`, NULL)) STORED NULL,
        CONSTRAINT `pk_topic_requests` PRIMARY KEY (`id`),
        CONSTRAINT `ak_topic_requests_id_student_group_id` UNIQUE (`id`, `student_group_id`),
        CONSTRAINT `ck_topic_requests_proposal_title` CHECK (`type` <> 'PROPOSAL' OR `proposed_title` IS NOT NULL),
        CONSTRAINT `fk_topic_requests_lecturer_groups_lecturer_group_id_class_id` FOREIGN KEY (`lecturer_group_id`, `class_id`) REFERENCES `lecturer_groups` (`id`, `class_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_topic_requests_student_groups_student_group_id_class_id` FOREIGN KEY (`student_group_id`, `class_id`) REFERENCES `student_groups` (`id`, `class_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_topic_requests_topics_topic_id_lecturer_group_id_class_id` FOREIGN KEY (`topic_id`, `lecturer_group_id`, `class_id`) REFERENCES `topics` (`id`, `lecturer_group_id`, `class_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_topic_requests_users_reviewed_by_id` FOREIGN KEY (`reviewed_by_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_topic_requests_users_submitted_by_id` FOREIGN KEY (`submitted_by_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `topic_assignments` (
        `id` int NOT NULL AUTO_INCREMENT,
        `class_id` int NOT NULL,
        `topic_id` int NOT NULL,
        `student_group_id` int NOT NULL,
        `request_id` int NOT NULL,
        `assigned_by_id` int NOT NULL,
        `assigned_at` datetime(6) NOT NULL,
        `progress_status` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `unassigned_at` datetime(6) NULL,
        `unassigned_by_id` int NULL,
        `unassign_reason` varchar(1000) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NULL,
        `created_at` datetime(6) NOT NULL,
        `updated_at` datetime(6) NOT NULL,
        `active_topic_key` int AS (IF(`unassigned_at` IS NULL, `topic_id`, NULL)) STORED NULL,
        `active_group_key` int AS (IF(`unassigned_at` IS NULL, `student_group_id`, NULL)) STORED NULL,
        CONSTRAINT `pk_topic_assignments` PRIMARY KEY (`id`),
        CONSTRAINT `ck_topic_assignments_unassign_reason` CHECK (`unassigned_at` IS NULL OR `unassign_reason` IS NOT NULL),
        CONSTRAINT `fk_topic_assignments_student_groups_student_group_id_class_id` FOREIGN KEY (`student_group_id`, `class_id`) REFERENCES `student_groups` (`id`, `class_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_topic_assignments_topic_requests_request_id_student_group_id` FOREIGN KEY (`request_id`, `student_group_id`) REFERENCES `topic_requests` (`id`, `student_group_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_topic_assignments_topics_topic_id_class_id` FOREIGN KEY (`topic_id`, `class_id`) REFERENCES `topics` (`id`, `class_id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_topic_assignments_users_assigned_by_id` FOREIGN KEY (`assigned_by_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_topic_assignments_users_unassigned_by_id` FOREIGN KEY (`unassigned_by_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE TABLE `progress_updates` (
        `id` int NOT NULL AUTO_INCREMENT,
        `assignment_id` int NOT NULL,
        `status` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `content` text CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci NOT NULL,
        `created_by_id` int NOT NULL,
        `created_at` datetime(6) NOT NULL,
        CONSTRAINT `pk_progress_updates` PRIMARY KEY (`id`),
        CONSTRAINT `fk_progress_updates_topic_assignments_assignment_id` FOREIGN KEY (`assignment_id`) REFERENCES `topic_assignments` (`id`) ON DELETE RESTRICT,
        CONSTRAINT `fk_progress_updates_users_created_by_id` FOREIGN KEY (`created_by_id`) REFERENCES `users` (`id`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_audit_logs_actor_user_id` ON `audit_logs` (`actor_user_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_audit_logs_created_at` ON `audit_logs` (`created_at`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_audit_logs_entity_type_entity_id` ON `audit_logs` (`entity_type`, `entity_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_class_students_added_by_id` ON `class_students` (`added_by_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_class_students_removed_by_id` ON `class_students` (`removed_by_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_class_students_student_id` ON `class_students` (`student_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_lecturer_group_members_assigned_by_id` ON `lecturer_group_members` (`assigned_by_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_lecturer_group_members_leader_key` ON `lecturer_group_members` (`leader_key`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_lecturer_group_members_lecturer_id` ON `lecturer_group_members` (`lecturer_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_lecturer_groups_class_id_name` ON `lecturer_groups` (`class_id`, `name`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_lecturer_groups_created_by_id` ON `lecturer_groups` (`created_by_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_lecturers_lecturer_code` ON `lecturers` (`lecturer_code`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_notifications_user_id_is_read_created_at` ON `notifications` (`user_id`, `is_read`, `created_at`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_progress_updates_assignment_id_created_at` ON `progress_updates` (`assignment_id`, `created_at`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_progress_updates_created_by_id` ON `progress_updates` (`created_by_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_refresh_tokens_token_hash` ON `refresh_tokens` (`token_hash`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_refresh_tokens_user_id` ON `refresh_tokens` (`user_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_student_group_invitations_class_id_invited_student_id` ON `student_group_invitations` (`class_id`, `invited_student_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_student_group_invitations_group_id_class_id` ON `student_group_invitations` (`group_id`, `class_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_student_group_invitations_group_id_pending_key` ON `student_group_invitations` (`group_id`, `pending_key`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_student_group_invitations_invited_by_id` ON `student_group_invitations` (`invited_by_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_student_group_invitations_invited_student_id_status` ON `student_group_invitations` (`invited_student_id`, `status`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_student_group_members_class_id_active_student_key` ON `student_group_members` (`class_id`, `active_student_key`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_student_group_members_class_id_student_id` ON `student_group_members` (`class_id`, `student_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_student_group_members_group_id_class_id` ON `student_group_members` (`group_id`, `class_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_student_group_members_group_id_left_at` ON `student_group_members` (`group_id`, `left_at`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_student_groups_class_id_active_name_key` ON `student_groups` (`class_id`, `active_name_key`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_student_groups_class_id_leader_student_id` ON `student_groups` (`class_id`, `leader_student_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_student_groups_leader_student_id` ON `student_groups` (`leader_student_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_students_student_code` ON `students` (`student_code`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_topic_assignments_active_group_key` ON `topic_assignments` (`active_group_key`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_topic_assignments_active_topic_key` ON `topic_assignments` (`active_topic_key`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_assignments_assigned_by_id` ON `topic_assignments` (`assigned_by_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_topic_assignments_request_id` ON `topic_assignments` (`request_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_assignments_request_id_student_group_id` ON `topic_assignments` (`request_id`, `student_group_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_assignments_student_group_id_class_id` ON `topic_assignments` (`student_group_id`, `class_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_assignments_topic_id_class_id` ON `topic_assignments` (`topic_id`, `class_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_assignments_unassigned_by_id` ON `topic_assignments` (`unassigned_by_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_topic_classes_code` ON `topic_classes` (`code`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_classes_created_by_id` ON `topic_classes` (`created_by_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_classes_main_lecturer_id` ON `topic_classes` (`main_lecturer_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_classes_status` ON `topic_classes` (`status`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_requests_lecturer_group_id_class_id` ON `topic_requests` (`lecturer_group_id`, `class_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_requests_lecturer_group_id_status` ON `topic_requests` (`lecturer_group_id`, `status`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_topic_requests_pending_key` ON `topic_requests` (`pending_key`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_requests_reviewed_by_id` ON `topic_requests` (`reviewed_by_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_requests_student_group_id_class_id` ON `topic_requests` (`student_group_id`, `class_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_requests_submitted_by_id` ON `topic_requests` (`submitted_by_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_requests_topic_id_lecturer_group_id_class_id` ON `topic_requests` (`topic_id`, `lecturer_group_id`, `class_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topic_requests_topic_id_status` ON `topic_requests` (`topic_id`, `status`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topics_class_id_status` ON `topics` (`class_id`, `status`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topics_created_by_id` ON `topics` (`created_by_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_topics_lecturer_group_id_class_id` ON `topics` (`lecturer_group_id`, `class_id`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_topics_lecturer_group_id_title` ON `topics` (`lecturer_group_id`, `title`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_users_email` ON `users` (`email`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE INDEX `ix_users_role` ON `users` (`role`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    CREATE UNIQUE INDEX `ix_users_username` ON `users` (`username`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `migration_id` = '20261021143402_InitialCreate') THEN

    INSERT INTO `__EFMigrationsHistory` (`migration_id`, `product_version`)
    VALUES ('20261021143402_InitialCreate', '8.0.32');

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

COMMIT;

