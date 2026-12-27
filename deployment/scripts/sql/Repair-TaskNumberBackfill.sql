-- Run as raavi_migrator when Migrator failed: Cannot insert NULL into column 'Number' (TM2 backfill under RLS).
-- Then re-run ConfigSync or Raavi.Migrator.

SET XACT_ABORT ON;
BEGIN TRAN;

ALTER SECURITY POLICY [security].[TenantIsolation] WITH (STATE = OFF);

IF COL_LENGTH('content.Tasks', 'Number') IS NULL
BEGIN
    RAISERROR(N'Column content.Tasks.Number does not exist; use Migrator only.', 16, 1);
    ROLLBACK TRAN;
    RETURN;
END;

;WITH numbered AS (
    SELECT t.Id,
           ISNULL((SELECT MAX(x.Number) FROM content.Tasks AS x WHERE x.TenantId = t.TenantId AND x.Number IS NOT NULL), 0)
           + ROW_NUMBER() OVER (PARTITION BY t.TenantId ORDER BY t.CreatedAt, t.Id) AS rn
    FROM content.Tasks AS t
    WHERE t.Number IS NULL
)
UPDATE task
SET Number = numbered.rn
FROM content.Tasks AS task
INNER JOIN numbered ON task.Id = numbered.Id;

IF EXISTS (SELECT 1 FROM content.Tasks WHERE Number IS NULL)
BEGIN
    RAISERROR(N'Some tasks still have NULL Number.', 16, 1);
    ROLLBACK TRAN;
    RETURN;
END;

IF EXISTS (
    SELECT 1 FROM sys.columns AS c
    INNER JOIN sys.tables AS tb ON c.object_id = tb.object_id
    INNER JOIN sys.schemas AS s ON tb.schema_id = s.schema_id
    WHERE s.name = N'content' AND tb.name = N'Tasks' AND c.name = N'Number' AND c.is_nullable = 1)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[content].[Tasks]') AND [c].[name] = N'Number');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [content].[Tasks] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [content].[Tasks] ALTER COLUMN [Number] int NOT NULL;
END;

IF OBJECT_ID(N'content.TaskNumberSequences', N'U') IS NOT NULL
BEGIN
    INSERT INTO content.TaskNumberSequences (Id, TenantId, NextNumber)
    SELECT NEWID(), t.TenantId, t.MaxNumber + 1
    FROM (
        SELECT TenantId, MAX(Number) AS MaxNumber
        FROM content.Tasks
        GROUP BY TenantId
    ) AS t
    WHERE NOT EXISTS (
        SELECT 1 FROM content.TaskNumberSequences AS s WHERE s.TenantId = t.TenantId);
END;

ALTER SECURITY POLICY [security].[TenantIsolation] WITH (STATE = ON);

COMMIT TRAN;