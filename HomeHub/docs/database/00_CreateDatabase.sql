-- HomeHub – vytvoření prázdné databáze.
-- Spusť v SSMS (F5) jako první. Tabulky pak vytvoří skript HomeHub.sql
-- vygenerovaný z EF Core migrací (viz docs/database/Databaze.md).

IF DB_ID(N'HomeHub') IS NULL
BEGIN
    CREATE DATABASE [HomeHub];
END
GO
