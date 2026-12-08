-- Создаёт учебную базу. Существующая база сохраняется при повторном запуске.
USE [master];
GO

IF DB_ID(N'NorbitStore') IS NULL
    CREATE DATABASE [NorbitStore];
GO
