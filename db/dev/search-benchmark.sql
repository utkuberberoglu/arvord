/* ============================================================================
   Development: search speed measurement (synthetic requests)
   ----------------------------------------------------------------------------
   Run it ONLY IN A TEST DATABASE (like BPM_Test); not on live BPM.
   Adds $(Count) synthetic requests to the active version of the named process (the process
   must be published and have a Text field): at most 4 submitted steps per request
   (FieldValues + SearchText filled), then
   runs the application's search query (SqlServerArchiveSearch) with a few typical words
   and prints the durations. Without a full-text index, only the data is generated.

   Example (1 million requests = 4 million step rows; takes minutes):
     sqlcmd -S ".\SQLEXPRESS" -d BPM_Test -I -b -i db\dev\search-benchmark.sql -v Count=1000000 Process="Process name"
   Target (plan): p95 < 300 ms; except a very common word without a filter.
   Word distribution: "rare" ~0.1%, "medium" ~5%, "common" ~50% (same as the plan table).
   ============================================================================ */

SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DECLARE @Count INT = $(Count);
DECLARE @Template UNIQUEIDENTIFIER = (SELECT Id FROM dbo.TemplateWorkflows WHERE Name = N'$(Process)');
DECLARE @User UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.Users WHERE IsDeleted = 0 ORDER BY CreatedAt);
DECLARE @Version UNIQUEIDENTIFIER = (SELECT Id FROM dbo.TemplateWorkflowVersions WHERE TemplateWorkflowId = @Template AND IsActive = 1);
DECLARE @Field UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.TemplateWorkflowFields
    WHERE TemplateWorkflowId = @Template AND IsDeleted = 0 AND ParentFieldId IS NULL AND DataType = N'Text' ORDER BY SortOrder);
IF @Version IS NULL OR @Field IS NULL
BEGIN
    RAISERROR (N'Process not found, or it has no active version or no Text field: set up and publish the process first.', 16, 1);
    RETURN;
END;

-- Requests: n = 1..@Count. The dates spread over the last 3 years.
WITH N AS (
    SELECT TOP (@Count) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects a CROSS JOIN sys.all_objects b CROSS JOIN sys.all_objects c
)
INSERT INTO dbo.WorkflowInstances (Id, TemplateWorkflowId, TemplateWorkflowVersionId, InitiatorUserId, Status, FormData, StartedAt, CompletedAt)
SELECT NEWID(), @Template, @Version, @User, N'Completed', NULL,
       DATEADD(MINUTE, -(n % 1576800), SYSUTCDATETIME()), DATEADD(MINUTE, -(n % 1576800) + 60, SYSUTCDATETIME())
FROM N;

-- 4 steps per request; text: shared words + a rare/medium/common word depending on n.
WITH I AS (
    SELECT Id, StartedAt, ROW_NUMBER() OVER (ORDER BY Id) AS n
    FROM dbo.WorkflowInstances
    WHERE TemplateWorkflowId = @Template AND FormData IS NULL AND Status = N'Completed'
      AND NOT EXISTS (SELECT 1 FROM dbo.WorkflowSteps ws WHERE ws.WorkflowInstanceId = dbo.WorkflowInstances.Id)
), S AS (
    SELECT s.Id AS StepId, ROW_NUMBER() OVER (ORDER BY s.SortOrder) AS k
    FROM dbo.TemplateWorkflowSteps s WHERE s.TemplateWorkflowId = @Template
)
INSERT INTO dbo.WorkflowSteps (Id, WorkflowInstanceId, TemplateWorkflowStepId, CreatedAt, FieldValues, SearchText)
SELECT NEWID(), I.Id, S.StepId, DATEADD(MINUTE, S.k * 10, I.StartedAt),
       N'{"' + LOWER(CAST(@Field AS NVARCHAR(36))) + N'":"synthetic request ' + CAST(I.n AS NVARCHAR(20)) + N'"}',
       N'synthetic request ' + CAST(I.n AS NVARCHAR(20))
         + CASE WHEN I.n % 1000 = 0 THEN N' rareword' ELSE N'' END
         + CASE WHEN I.n % 20 = 0 THEN N' mediumword' ELSE N'' END
         + CASE WHEN I.n % 2 = 0 THEN N' common' ELSE N'' END
FROM I CROSS JOIN S
WHERE S.k <= 4;

SELECT COUNT(*) AS Requests FROM dbo.WorkflowInstances;
SELECT COUNT(*) AS Steps, SUM(CAST(DATALENGTH(SearchText) AS BIGINT)) / 1048576 AS SearchTextMB FROM dbo.WorkflowSteps;
GO

-- Measurement: the application's query (SqlServerArchiveSearch.FindAsync), the first 51 rows. Waits until the index
-- is filled.
IF FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') = 0
   OR NOT EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID(N'dbo.WorkflowSteps'))
BEGIN
    PRINT N'No full-text index: measurement skipped (only data was generated).';
    RETURN;
END;

WHILE FULLTEXTCATALOGPROPERTY('BpmSearch', 'PopulateStatus') <> 0
    WAITFOR DELAY '00:00:05';

DECLARE @terms TABLE (Name NVARCHAR(40), Terms NVARCHAR(200), Filtered BIT);
INSERT INTO @terms VALUES
    (N'rare',                  N'"rareword*"',                   0),
    (N'medium',                N'"mediumword*"',                 0),
    (N'common (no filter)',    N'"common*"',                     0),
    (N'common (last 30 days)', N'"common*"',                     1),
    (N'two words',             N'"synthetic*" AND "rareword*"',  0);

DECLARE @sql NVARCHAR(MAX), @name NVARCHAR(40), @t NVARCHAR(200), @filtered BIT, @start DATETIME2(7), @rows INT, @from DATETIME2(0);
DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT Name, Terms, Filtered FROM @terms;
OPEN c;
FETCH NEXT FROM c INTO @name, @t, @filtered;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @from = CASE WHEN @filtered = 1 THEN DATEADD(DAY, -30, SYSUTCDATETIME()) END;
    SET @start = SYSDATETIME();
    -- Dynamic SQL: CONTAINSTABLE does not even compile without the full-text index.
    -- Like the app: without a filter only the best 5000 candidates by rank.
    SET @sql = N'
        SELECT @rows = COUNT(*) FROM (
            SELECT s.Id FROM CONTAINSTABLE(dbo.WorkflowSteps, SearchText, @t' + CASE WHEN @filtered = 1 THEN N'' ELSE N', 5000' END + N') ft
            JOIN dbo.WorkflowSteps s ON s.Id = ft.[KEY]
            JOIN dbo.WorkflowInstances i ON i.Id = s.WorkflowInstanceId
            WHERE @from IS NULL OR s.CreatedAt >= @from
            ORDER BY s.CreatedAt DESC, s.Id OFFSET 0 ROWS FETCH NEXT 51 ROWS ONLY) x;';
    EXEC sp_executesql @sql,
        N'@t NVARCHAR(200), @from DATETIME2(0), @rows INT OUTPUT', @t = @t, @from = @from, @rows = @rows OUTPUT;
    PRINT CONCAT(@name, N': ', @rows, N' rows, ', DATEDIFF(MILLISECOND, @start, SYSDATETIME()), N' ms');
    FETCH NEXT FROM c INTO @name, @t, @filtered;
END;
CLOSE c;
DEALLOCATE c;
GO
