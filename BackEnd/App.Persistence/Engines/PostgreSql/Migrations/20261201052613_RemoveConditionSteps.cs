using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.PostgreSql.Migrations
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
            // The Condition steps go before the checks change (written for PostgreSQL; one transaction, the migration's).
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                    fk record;
                BEGIN
                    -- 1. Each Condition row's stand-in: the row its path left (the latest row of that step, taken with the
                    --    path's action, not after it), walking back over Condition rows; none found - the process's start record.
                    CREATE TEMP TABLE condition_rows ("Id" uuid PRIMARY KEY, "InstanceId" uuid NOT NULL, "StandIn" uuid,
                        "DelegationAssignmentId" uuid) ON COMMIT DROP;
                    INSERT INTO condition_rows ("Id", "InstanceId", "StandIn", "DelegationAssignmentId")
                    SELECT r."Id", r."WorkflowInstanceId",
                        (SELECT x."Id" FROM "WorkflowSteps" x
                            LEFT JOIN "WorkflowStepActions" a ON a."Id" = x."WorkflowStepActionId"
                         WHERE x."WorkflowInstanceId" = r."WorkflowInstanceId" AND x."Id" <> r."Id"
                            AND x."TemplateWorkflowStepId" = p."FromStepId" AND x."CreatedAt" <= r."CreatedAt"
                            AND (p."TemplateWorkflowStepActionId" IS NULL OR a."TemplateWorkflowStepActionId" = p."TemplateWorkflowStepActionId")
                         ORDER BY x."CreatedAt" DESC LIMIT 1),
                        r."DelegationAssignmentId"
                    FROM "WorkflowSteps" r
                    JOIN "TemplateWorkflowSteps" s ON s."Id" = r."TemplateWorkflowStepId"
                    LEFT JOIN "TemplateWorkflowTransitions" p ON p."Id" = r."TemplateWorkflowTransitionId"
                    WHERE s."StepType" = 'Condition';
                    FOR i IN 1..50 LOOP
                        UPDATE condition_rows c SET "StandIn" = d."StandIn" FROM condition_rows d WHERE d."Id" = c."StandIn";
                        EXIT WHEN NOT FOUND;
                    END LOOP;
                    UPDATE condition_rows c SET "StandIn" = (SELECT x."Id" FROM "WorkflowSteps" x
                            WHERE x."WorkflowInstanceId" = c."InstanceId" AND NOT EXISTS (SELECT 1 FROM condition_rows k WHERE k."Id" = x."Id")
                            ORDER BY (x."TemplateWorkflowTransitionId" IS NULL) DESC, x."CreatedAt" LIMIT 1)
                    WHERE c."StandIn" IS NULL OR EXISTS (SELECT 1 FROM condition_rows k WHERE k."Id" = c."StandIn");

                    -- 2. What points to a Condition row (every foreign key to WorkflowSteps: a sub-process's parent, and the
                    --    process tables' references - data a path's condition wrote with RunStepId) points to its stand-in.
                    FOR fk IN
                        SELECT n.nspname AS sch, t.relname AS tbl, a.attname AS col
                        FROM pg_constraint k
                        JOIN pg_class t ON t.oid = k.conrelid
                        JOIN pg_namespace n ON n.oid = t.relnamespace
                        JOIN pg_attribute a ON a.attrelid = k.conrelid AND a.attnum = k.conkey[1]
                        WHERE k.contype = 'f' AND k.confrelid = '"WorkflowSteps"'::regclass
                    LOOP
                        EXECUTE format('UPDATE %I.%I t SET %I = m."StandIn" FROM condition_rows m WHERE m."Id" = t.%I',
                            fk.sch, fk.tbl, fk.col, fk.col);
                    END LOOP;

                    -- 3. A row a path from or to a Condition step opened, not a Condition row itself, stays without its path.
                    UPDATE "WorkflowSteps" r SET "TemplateWorkflowTransitionId" = NULL, "UpdatedAt" = (now() AT TIME ZONE 'utc')
                    FROM "TemplateWorkflowTransitions" p
                    WHERE p."Id" = r."TemplateWorkflowTransitionId"
                        AND NOT EXISTS (SELECT 1 FROM condition_rows c WHERE c."Id" = r."Id")
                        AND (p."FromStepId" IN (SELECT "Id" FROM "TemplateWorkflowSteps" WHERE "StepType" = 'Condition')
                            OR p."ToStepId" IN (SELECT "Id" FROM "TemplateWorkflowSteps" WHERE "StepType" = 'Condition'));

                    -- 4. A running process that passed a Condition step and has no open task left (WorkflowStepTypes.IsOpenTask:
                    --    a Task row, or a Start row a path opened, without an action) is Completed, as the engine does.
                    UPDATE "WorkflowInstances" w SET "Status" = 'Completed', "CompletedAt" = (now() AT TIME ZONE 'utc'),
                        "UpdatedAt" = (now() AT TIME ZONE 'utc')
                    WHERE w."Status" = 'Running'
                        AND EXISTS (SELECT 1 FROM condition_rows c WHERE c."InstanceId" = w."Id")
                        AND NOT EXISTS (SELECT 1 FROM "WorkflowSteps" r JOIN "TemplateWorkflowSteps" s ON s."Id" = r."TemplateWorkflowStepId"
                            WHERE r."WorkflowInstanceId" = w."Id" AND r."WorkflowStepActionId" IS NULL
                                AND NOT EXISTS (SELECT 1 FROM condition_rows c WHERE c."Id" = r."Id")
                                AND (s."StepType" = 'Task' OR (s."StepType" = 'Start' AND r."TemplateWorkflowTransitionId" IS NOT NULL)));

                    -- 5. The Condition rows, then the steps with what they own: their paths, actions, field modes, sub-processes
                    --    and lists (and a Condition row's delegation list, never made in practice).
                    CREATE TEMP TABLE condition_lists ("Id" uuid PRIMARY KEY) ON COMMIT DROP;
                    INSERT INTO condition_lists ("Id")
                    SELECT "AssignmentId" FROM "TemplateWorkflowSteps" WHERE "StepType" = 'Condition' AND "AssignmentId" IS NOT NULL
                    UNION SELECT "WatchAssignmentId" FROM "TemplateWorkflowSteps" WHERE "StepType" = 'Condition' AND "WatchAssignmentId" IS NOT NULL
                    UNION SELECT "DelegationAssignmentId" FROM condition_rows WHERE "DelegationAssignmentId" IS NOT NULL;
                    DELETE FROM "WorkflowSteps" r USING condition_rows c WHERE c."Id" = r."Id";
                    DELETE FROM "TemplateWorkflowTransitions"
                    WHERE "FromStepId" IN (SELECT "Id" FROM "TemplateWorkflowSteps" WHERE "StepType" = 'Condition')
                        OR "ToStepId" IN (SELECT "Id" FROM "TemplateWorkflowSteps" WHERE "StepType" = 'Condition');
                    UPDATE "TemplateWorkflowSteps" SET "TimerMinutes" = NULL, "TimerActionId" = NULL, "SubProcessesDoneActionId" = NULL
                    WHERE "StepType" = 'Condition';
                    DELETE FROM "TemplateWorkflowStepActions" WHERE "TemplateWorkflowStepId" IN (SELECT "Id" FROM "TemplateWorkflowSteps" WHERE "StepType" = 'Condition');
                    DELETE FROM "TemplateWorkflowStepFields" WHERE "TemplateWorkflowStepId" IN (SELECT "Id" FROM "TemplateWorkflowSteps" WHERE "StepType" = 'Condition');
                    DELETE FROM "TemplateWorkflowRelations" WHERE "ParentTemplateWorkflowStepId" IN (SELECT "Id" FROM "TemplateWorkflowSteps" WHERE "StepType" = 'Condition');
                    DELETE FROM "TemplateWorkflowSteps" WHERE "StepType" = 'Condition';
                    DELETE FROM "Assignments" WHERE "Id" IN (SELECT "Id" FROM condition_lists);

                    -- 6. Every saved version without its Condition steps (a version's "type": "Condition"), the paths from or
                    --    to them and their own pages. Only the elements go: each one kept is the version's own text (json, not
                    --    jsonb, keeps it as written), so the rest reads as before (VersionContent's camelCase JSON).
                    UPDATE "TemplateWorkflowVersions" v SET "Content" = '{"steps":['
                        || COALESCE((SELECT string_agg(e.value::text, ',' ORDER BY e.n)
                               FROM json_array_elements(v."Content"::json -> 'steps') WITH ORDINALITY e(value, n)
                               WHERE (e.value ->> 'type') IS DISTINCT FROM 'Condition'), '')
                        || '],"paths":['
                        || COALESCE((SELECT string_agg(e.value::text, ',' ORDER BY e.n)
                               FROM json_array_elements(v."Content"::json -> 'paths') WITH ORDINALITY e(value, n)
                               WHERE NOT EXISTS (SELECT 1 FROM json_array_elements(v."Content"::json -> 'steps') s
                                   WHERE s.value ->> 'type' = 'Condition' AND (s.value ->> 'id') IN (e.value ->> 'from', e.value ->> 'to'))), '')
                        || '],"fields":' || COALESCE((v."Content"::json -> 'fields')::text, '[]')
                        || ',"pages":['
                        || COALESCE((SELECT string_agg(e.value::text, ',' ORDER BY e.n)
                               FROM json_array_elements(v."Content"::json -> 'pages') WITH ORDINALITY e(value, n)
                               WHERE NOT EXISTS (SELECT 1 FROM json_array_elements(v."Content"::json -> 'steps') s
                                   WHERE s.value ->> 'type' = 'Condition' AND s.value ->> 'id' = e.value ->> 'step')), '')
                        || ']}',
                        "UpdatedAt" = (now() AT TIME ZONE 'utc')
                    WHERE EXISTS (SELECT 1 FROM json_array_elements(v."Content"::json -> 'steps') s WHERE s.value ->> 'type' = 'Condition');

                    DROP TABLE condition_lists;
                    DROP TABLE condition_rows;
                END $$;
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
                sql: "\"FromStepId\" <> \"ToStepId\" OR \"TemplateWorkflowStepActionId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TplWfSteps_StepType",
                table: "TemplateWorkflowSteps",
                sql: "\"StepType\" IN ('Start', 'Task')");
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
                sql: "\"FromStepId\" <> \"ToStepId\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TplWfSteps_StepType",
                table: "TemplateWorkflowSteps",
                sql: "\"StepType\" IN ('Start', 'Task', 'Condition')");
        }
    }
}
