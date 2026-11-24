-- ЗнайДе: 01 / Створення БД. Виконувати в SSMS окремим запитом.
USE master;
GO
IF DB_ID(N'ZnaiDeDB') IS NULL
BEGIN
    EXEC(N'CREATE DATABASE [ZnaiDeDB]');
END;
GO
USE [ZnaiDeDB];
GO
SELECT DB_NAME() AS CurrentDatabase;
GO
