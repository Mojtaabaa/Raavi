-- Verify WikiOrphanSchemaSync objects (read-only). Run on Raavi after repair or upgrade.
-- COL_LENGTH: -1 = column missing; NULL = nvarchar(max) exists (do not use IS NULL to detect missing columns).

SET NOCOUNT ON;

SELECT DB_NAME() AS DatabaseName;

SELECT N'content.__EFMigrationsHistory' AS CheckArea, MigrationId, ProductVersion
FROM [content].[__EFMigrationsHistory]
WHERE MigrationId IN (N'20261119092002_WikiOrphanSchemaSync', N'20261119121218_WikiTemplatesVariablesJsonRepair')
ORDER BY MigrationId;

SELECT
    N'Columns' AS CheckArea,
    CASE WHEN EXISTS (
        SELECT 1 FROM sys.columns c
        INNER JOIN sys.tables t ON c.object_id = t.object_id
        INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
        WHERE s.name = N'content' AND t.name = N'Templates' AND c.name = N'VariablesJson'
    ) THEN N'OK' ELSE N'MISSING' END AS Templates_VariablesJson,
    COL_LENGTH('content.Templates', 'VariablesJson') AS Templates_VariablesJson_COL_LENGTH,
    CASE WHEN EXISTS (
        SELECT 1 FROM sys.columns c
        INNER JOIN sys.tables t ON c.object_id = t.object_id
        INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
        WHERE s.name = N'content' AND t.name = N'CalendarEvents' AND c.name = N'SourceUid'
    ) THEN N'OK' ELSE N'MISSING' END AS CalendarEvents_SourceUid,
    COL_LENGTH('content.CalendarEvents', 'SourceUid') AS CalendarEvents_SourceUid_COL_LENGTH;

SELECT
    N'Objects' AS CheckArea,
    CASE WHEN OBJECT_ID(N'[content].[AiPrompts]', N'U') IS NOT NULL THEN N'OK' ELSE N'MISSING' END AS AiPrompts,
    CASE WHEN OBJECT_ID(N'[content].[AiPromptExecutions]', N'U') IS NOT NULL THEN N'OK' ELSE N'MISSING' END AS AiPromptExecutions,
    CASE WHEN OBJECT_ID(N'[content].[IcsSubscriptions]', N'U') IS NOT NULL THEN N'OK' ELSE N'MISSING' END AS IcsSubscriptions,
    CASE WHEN OBJECT_ID(N'[content].[PersonalCalendarLinks]', N'U') IS NOT NULL THEN N'OK' ELSE N'MISSING' END AS PersonalCalendarLinks,
    CASE WHEN OBJECT_ID(N'[content].[PageViewBuckets]', N'U') IS NOT NULL THEN N'OK' ELSE N'MISSING' END AS PageViewBuckets;

SELECT
    N'Index' AS CheckArea,
    CASE WHEN EXISTS (
        SELECT 1 FROM sys.indexes
        WHERE name = N'IX_CalendarEvents_TenantId_CalendarId_SourceUid'
          AND object_id = OBJECT_ID(N'[content].[CalendarEvents]'))
    THEN N'OK' ELSE N'MISSING' END AS IX_CalendarEvents_SourceUid;

GO