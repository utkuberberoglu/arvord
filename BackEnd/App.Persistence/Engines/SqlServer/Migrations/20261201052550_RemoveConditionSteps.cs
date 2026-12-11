using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// The Condition step type goes (2026-12-01, owner's decision: a box nobody works on, without Pre-work or Post-work, was
    /// taken for a work step); a path's own condition ([Transition]) decides where a process goes. CK_TplWfSteps_StepType
    /// takes only 'Start' and 'Task'. A path an action takes may lead back to its own step (the step opens again, a
    /// revisit): CK_TplWfTransitions_NoSelfLoop (every path) became CK_TplWfTransitions_NoAutoLoop (only an automatic path
    /// may not). The existing Condition steps are deleted completely (the owner chose "delete completely"), before the new
    /// check: their rows in processes (process data pointing to one of them - a reference to WorkflowSteps, as a path's
    /// condition could write with RunStepId - points to the row whose action led there first), the paths from or to them
    /// (a row such a path opened that is not a Condition row stays, its path cleared), their actions, field modes, lists and
    /// sub-processes, and their place in every saved version (steps, paths from or to them, their pages - the rest of the
    /// version's text is kept as it was, so a design equal to its latest version still is).
    /// Customer data impact: every Condition step goes from the design, from every saved version and from every process
    /// that passed it; a step reached through one stays but no longer shows how it was reached (its ArrivedBy is null); a
    /// running process this leaves with no open task (it waited on its start, reached again through a Condition step) is
    /// Completed now, as the engine completes any process with no open task; process data that pointed to a Condition
    /// step's row points to the row whose action led there. The engine's rule changes with it: an action whose paths'
    /// conditions all fail ends its branch (the process is Completed when no task is left) instead of being refused.
    /// Down puts the checks back only; the deleted rows do not come back.
    /// </summary>
    public partial class RemoveConditionSteps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The Condition steps go before the checks change (written for SQL Server; one transaction, the migration's).
            migrationBuilder.Sql("""
                -- 1. Each Condition row's stand-in: the row its path left (the latest row of that step, taken with the path's
                --    action, not after it), walking back over Condition rows; none found - the process's start record.
                CREATE TABLE #ConditionRows (Id uniqueidentifier NOT NULL PRIMARY KEY, InstanceId uniqueidentifier NOT NULL,
                    StandIn uniqueidentifier NULL, DelegationAssignmentId uniqueidentifier NULL);
                INSERT INTO #ConditionRows (Id, InstanceId, StandIn, DelegationAssignmentId)
                SELECT r.Id, r.WorkflowInstanceId,
                    (SELECT TOP (1) x.Id FROM WorkflowSteps x
                        LEFT JOIN WorkflowStepActions a ON a.Id = x.WorkflowStepActionId
                     WHERE x.WorkflowInstanceId = r.WorkflowInstanceId AND x.Id <> r.Id
                        AND x.TemplateWorkflowStepId = p.FromStepId AND x.CreatedAt <= r.CreatedAt
                        AND (p.TemplateWorkflowStepActionId IS NULL OR a.TemplateWorkflowStepActionId = p.TemplateWorkflowStepActionId)
                     ORDER BY x.CreatedAt DESC),
                    r.DelegationAssignmentId
                FROM WorkflowSteps r
                JOIN TemplateWorkflowSteps s ON s.Id = r.TemplateWorkflowStepId
                LEFT JOIN TemplateWorkflowTransitions p ON p.Id = r.TemplateWorkflowTransitionId
                WHERE s.StepType = N'Condition';
                DECLARE @round int = 0;
                WHILE @round < 50 AND EXISTS (SELECT 1 FROM #ConditionRows c JOIN #ConditionRows d ON d.Id = c.StandIn)
                BEGIN
                    UPDATE c SET StandIn = d.StandIn FROM #ConditionRows c JOIN #ConditionRows d ON d.Id = c.StandIn;
                    SET @round += 1;
                END;
                UPDATE c SET StandIn = (SELECT TOP (1) x.Id FROM WorkflowSteps x
                        WHERE x.WorkflowInstanceId = c.InstanceId AND NOT EXISTS (SELECT 1 FROM #ConditionRows k WHERE k.Id = x.Id)
                        ORDER BY CASE WHEN x.TemplateWorkflowTransitionId IS NULL THEN 0 ELSE 1 END, x.CreatedAt)
                FROM #ConditionRows c
                WHERE c.StandIn IS NULL OR EXISTS (SELECT 1 FROM #ConditionRows k WHERE k.Id = c.StandIn);

                -- 2. What points to a Condition row (every foreign key to WorkflowSteps: a sub-process's parent, and the
                --    process tables' references - data a path's condition wrote with RunStepId) points to its stand-in.
                DECLARE @repoint nvarchar(max);
                SELECT @repoint = STRING_AGG(CONVERT(nvarchar(max), N'UPDATE t SET ' + QUOTENAME(c.name) + N' = m.StandIn FROM '
                        + QUOTENAME(OBJECT_SCHEMA_NAME(fk.parent_object_id)) + N'.' + QUOTENAME(OBJECT_NAME(fk.parent_object_id))
                        + N' t JOIN #ConditionRows m ON m.Id = t.' + QUOTENAME(c.name) + N';'), NCHAR(10))
                FROM sys.foreign_keys fk
                JOIN sys.foreign_key_columns fc ON fc.constraint_object_id = fk.object_id
                JOIN sys.columns c ON c.object_id = fc.parent_object_id AND c.column_id = fc.parent_column_id
                WHERE fk.referenced_object_id = OBJECT_ID(N'WorkflowSteps');
                IF @repoint IS NOT NULL
                    EXEC sp_executesql @repoint;

                -- 3. A row a path from or to a Condition step opened, not a Condition row itself, stays without its path.
                UPDATE r SET TemplateWorkflowTransitionId = NULL, UpdatedAt = SYSUTCDATETIME()
                FROM WorkflowSteps r
                JOIN TemplateWorkflowTransitions p ON p.Id = r.TemplateWorkflowTransitionId
                WHERE NOT EXISTS (SELECT 1 FROM #ConditionRows c WHERE c.Id = r.Id)
                    AND (p.FromStepId IN (SELECT Id FROM TemplateWorkflowSteps WHERE StepType = N'Condition')
                        OR p.ToStepId IN (SELECT Id FROM TemplateWorkflowSteps WHERE StepType = N'Condition'));

                -- 4. A running process that passed a Condition step and has no open task left (WorkflowStepTypes.IsOpenTask: a
                --    Task row, or a Start row a path opened, without an action) is Completed, as the engine does.
                UPDATE i SET Status = N'Completed', CompletedAt = SYSUTCDATETIME(), UpdatedAt = SYSUTCDATETIME()
                FROM WorkflowInstances i
                WHERE i.Status = N'Running'
                    AND EXISTS (SELECT 1 FROM #ConditionRows c WHERE c.InstanceId = i.Id)
                    AND NOT EXISTS (SELECT 1 FROM WorkflowSteps r JOIN TemplateWorkflowSteps s ON s.Id = r.TemplateWorkflowStepId
                        WHERE r.WorkflowInstanceId = i.Id AND r.WorkflowStepActionId IS NULL
                            AND NOT EXISTS (SELECT 1 FROM #ConditionRows c WHERE c.Id = r.Id)
                            AND (s.StepType = N'Task' OR (s.StepType = N'Start' AND r.TemplateWorkflowTransitionId IS NOT NULL)));

                -- 5. The Condition rows, then the steps with what they own: their paths, actions, field modes, sub-processes
                --    and lists (and a Condition row's delegation list, never made in practice).
                CREATE TABLE #ConditionLists (Id uniqueidentifier NOT NULL PRIMARY KEY);
                INSERT INTO #ConditionLists (Id)
                SELECT AssignmentId FROM TemplateWorkflowSteps WHERE StepType = N'Condition' AND AssignmentId IS NOT NULL
                UNION SELECT WatchAssignmentId FROM TemplateWorkflowSteps WHERE StepType = N'Condition' AND WatchAssignmentId IS NOT NULL
                UNION SELECT DelegationAssignmentId FROM #ConditionRows WHERE DelegationAssignmentId IS NOT NULL;
                DELETE r FROM WorkflowSteps r JOIN #ConditionRows c ON c.Id = r.Id;
                DELETE FROM TemplateWorkflowTransitions
                WHERE FromStepId IN (SELECT Id FROM TemplateWorkflowSteps WHERE StepType = N'Condition')
                    OR ToStepId IN (SELECT Id FROM TemplateWorkflowSteps WHERE StepType = N'Condition');
                UPDATE TemplateWorkflowSteps SET TimerMinutes = NULL, TimerActionId = NULL, SubProcessesDoneActionId = NULL
                WHERE StepType = N'Condition';
                DELETE FROM TemplateWorkflowStepActions WHERE TemplateWorkflowStepId IN (SELECT Id FROM TemplateWorkflowSteps WHERE StepType = N'Condition');
                DELETE FROM TemplateWorkflowStepFields WHERE TemplateWorkflowStepId IN (SELECT Id FROM TemplateWorkflowSteps WHERE StepType = N'Condition');
                DELETE FROM TemplateWorkflowRelations WHERE ParentTemplateWorkflowStepId IN (SELECT Id FROM TemplateWorkflowSteps WHERE StepType = N'Condition');
                DELETE FROM TemplateWorkflowSteps WHERE StepType = N'Condition';
                DELETE FROM Assignments WHERE Id IN (SELECT Id FROM #ConditionLists);

                -- 6. Every saved version without its Condition steps (a version's "type": "Condition"), the paths from or to
                --    them and their own pages. Only the elements go: each one kept is the version's own text (OPENJSON gives
                --    it as written), so the rest reads as before (VersionContent's camelCase JSON).
                UPDATE v SET Content = CONCAT(N'{"steps":[',
                        (SELECT STRING_AGG(CONVERT(nvarchar(max), s.[value]), N',') WITHIN GROUP (ORDER BY CONVERT(int, s.[key]))
                           FROM OPENJSON(v.Content, '$.steps') s WHERE ISNULL(JSON_VALUE(s.[value], '$.type'), N'') <> N'Condition'),
                        N'],"paths":[',
                        (SELECT STRING_AGG(CONVERT(nvarchar(max), p.[value]), N',') WITHIN GROUP (ORDER BY CONVERT(int, p.[key]))
                           FROM OPENJSON(v.Content, '$.paths') p
                           WHERE NOT EXISTS (SELECT 1 FROM OPENJSON(v.Content, '$.steps') s WHERE JSON_VALUE(s.[value], '$.type') = N'Condition'
                               AND JSON_VALUE(s.[value], '$.id') IN (JSON_VALUE(p.[value], '$.from'), JSON_VALUE(p.[value], '$.to')))),
                        N'],"fields":', ISNULL(JSON_QUERY(v.Content, '$.fields'), N'[]'),
                        N',"pages":[',
                        (SELECT STRING_AGG(CONVERT(nvarchar(max), g.[value]), N',') WITHIN GROUP (ORDER BY CONVERT(int, g.[key]))
                           FROM OPENJSON(v.Content, '$.pages') g
                           WHERE NOT EXISTS (SELECT 1 FROM OPENJSON(v.Content, '$.steps') s WHERE JSON_VALUE(s.[value], '$.type') = N'Condition'
                               AND JSON_VALUE(s.[value], '$.id') = JSON_VALUE(g.[value], '$.step'))),
                        N']}'),
                    UpdatedAt = SYSUTCDATETIME()
                FROM TemplateWorkflowVersions v
                WHERE EXISTS (SELECT 1 FROM OPENJSON(v.Content, '$.steps') s WHERE JSON_VALUE(s.[value], '$.type') = N'Condition');

                DROP TABLE #ConditionLists;
                DROP TABLE #ConditionRows;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_TplWfTransitions_NoSelfLoop",
                table: "TemplateWorkflowTransitions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TplWfSteps_StepType",
                table: "TemplateWorkflowSteps");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TplWfTransitions_NoAutoLoop",
                table: "TemplateWorkflowTransitions",
                sql: "[FromStepId] <> [ToStepId] OR [TemplateWorkflowStepActionId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TplWfSteps_StepType",
                table: "TemplateWorkflowSteps",
                sql: "[StepType] IN (N'Start', N'Task')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TplWfTransitions_NoAutoLoop",
                table: "TemplateWorkflowTransitions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TplWfSteps_StepType",
                table: "TemplateWorkflowSteps");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TplWfTransitions_NoSelfLoop",
                table: "TemplateWorkflowTransitions",
                sql: "[FromStepId] <> [ToStepId]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TplWfSteps_StepType",
                table: "TemplateWorkflowSteps",
                sql: "[StepType] IN (N'Start', N'Task', N'Condition')");
        }
    }
}
