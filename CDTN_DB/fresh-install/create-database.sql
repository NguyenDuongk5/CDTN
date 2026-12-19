-- CDTN fresh installation only.
-- This deliberately fails when `cdtn` already exists. It never drops or replaces a database.
-- Run this file once, then connect explicitly to `cdtn` before running migrate-latest.sql.

CREATE DATABASE `cdtn`
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_0900_ai_ci;

USE `cdtn`;

SELECT DATABASE() AS selected_database,
       DEFAULT_CHARACTER_SET_NAME AS default_character_set,
       DEFAULT_COLLATION_NAME AS default_collation
FROM information_schema.SCHEMATA
WHERE SCHEMA_NAME = DATABASE();
