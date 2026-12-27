-- Repair: VariablesJson missing on content.Templates while 20261119092002_WikiOrphanSchemaSync
-- is already in content.__EFMigrationsHistory.
--
-- SQL Server COL_LENGTH: -1 = column does NOT exist; NULL = column exists as nvarchar(max)/(max).
-- Do NOT use "IF COL_LENGTH(...) IS NULL" to detect a missing column — that condition is wrong.
--
-- Run on database Raavi with DDL rights (Migrator). Idempotent.

SET NOCOUNT ON;

DECLARE @db sysname = DB_NAME();
PRINT N'Database: ' + @db;

IF OBJECT_ID(N'[content].[Templates]', N'U') IS NULL
BEGIN
    RAISERROR(N'Table [content].[Templates] does not exist on this database.', 16, 1);
    RETURN;
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.columns c
    INNER JOIN sys.tables t ON c.object_id = t.object_id
    INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
    WHERE s.name = N'content' AND t.name = N'Templates' AND c.name = N'VariablesJson'
)
BEGIN
    BEGIN TRY
        ALTER TABLE [content].[Templates] ADD [VariablesJson] nvarchar(max) NULL;
        PRINT N'Added column [content].[Templates].[VariablesJson].';
    END TRY
    BEGIN CATCH
        DECLARE @msg nvarchar(4000) = ERROR_MESSAGE();
        RAISERROR(N'ALTER failed: %s', 16, 1, @msg);
        RETURN;
    END CATCH
END
ELSE
    PRINT N'Column [VariablesJson] already exists — no change.';

SELECT
    @db AS DatabaseName,
  CASE
    WHEN EXISTS (
        SELECT 1 FROM sys.columns c
        INNER JOIN sys.tables t ON c.object_id = t.object_id
        INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
        WHERE s.name = N'content' AND t.name = N'Templates' AND c.name = N'VariablesJson'
    ) THEN N'OK'
    ELSE N'MISSING'
  END AS VariablesJson_Status,
  COL_LENGTH('content.Templates', 'VariablesJson') AS VariablesJson_COL_LENGTH;

GO