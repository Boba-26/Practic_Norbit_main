-- Создаёт учебную базу. Существующая база сохраняется при повторном запуске.
-- GO завершает пакет SSMS. Этот скрипт выполняют отдельно от загрузки схемы.
USE [master];
GO

IF DB_ID(N'NorbitStore') IS NULL
    CREATE DATABASE [NorbitStore];
GO
