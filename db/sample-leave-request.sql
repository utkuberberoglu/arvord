/* ============================================================================
   Sample process: Leave Request (optional; it behaves like the customer's own
   processes: use it, change it or delete it).
   Code: BackEnd/App.Processes/LeaveRequest. The Ids are fixed: the code is bound
   to the design by GUID.

     Start --Send--> Request Check --Accept / Reject--> Result --Done--> ends
     (everyone)      (the initiator's manager)          (the initiator)

   Request Check needs somebody above the person who starts it in the organization
   chart; who acts on a step is changed in Design.
   Its tables (process schema) and the first leave types are made at the API's start
   from the code.

   Written once for both databases (names in double quotes, yes/no as '0' / '1').
   It runs once: a second run trips a primary key and nothing of it stays. A process
   named "Leave Request" that is there already stops it too.
   1. The API with this code has started once.
   2. Run it:
        SQL Server:  sqlcmd -S <server> -d <database> -I -b -i db\sample-leave-request.sql
        PostgreSQL:  psql -h <host> -U <user> -d <database> -v ON_ERROR_STOP=1 -f db/sample-leave-request.sql
   3. Restart the API: the process gets its v1, which new processes start on.
   ============================================================================ */

BEGIN TRANSACTION;

INSERT INTO "TemplateWorkflows" ("Id", "Name", "Status") VALUES ('9964db49-0027-4ba9-a231-20d75bf9690b', 'Leave Request', 'Active');

-- Who acts on each step: a list per step.
INSERT INTO "Assignments" ("Id") VALUES
    ('58b3af4f-7b62-482a-afb7-be35b3e3b4a3'),
    ('6c92c10c-e780-46a2-aeea-54307c19eb05'),
    ('076f7a50-31b5-4c60-912c-0e24d07d98df');
INSERT INTO "Assignees" ("AssignmentId", "AssigneeType") VALUES
    ('58b3af4f-7b62-482a-afb7-be35b3e3b4a3', 'Everyone'),
    ('6c92c10c-e780-46a2-aeea-54307c19eb05', 'InitiatorManager'),
    ('076f7a50-31b5-4c60-912c-0e24d07d98df', 'Initiator');

INSERT INTO "TemplateWorkflowSteps" ("Id", "TemplateWorkflowId", "Name", "StepType", "SortOrder", "AssignmentId") VALUES
    ('89f85985-cbf2-4a06-a413-7e002d93dae6', '9964db49-0027-4ba9-a231-20d75bf9690b', 'Start', 'Start', 0, '58b3af4f-7b62-482a-afb7-be35b3e3b4a3'),
    ('88aa1bd8-ad93-4205-a8bc-db145bed0e8f', '9964db49-0027-4ba9-a231-20d75bf9690b', 'Request Check', 'Task', 1, '6c92c10c-e780-46a2-aeea-54307c19eb05'),
    ('17a38368-6971-4142-b3e5-7da203e5a0b1', '9964db49-0027-4ba9-a231-20d75bf9690b', 'Result', 'Task', 2, '076f7a50-31b5-4c60-912c-0e24d07d98df');

-- Done has no path: it ends the process.
INSERT INTO "TemplateWorkflowStepActions" ("Id", "TemplateWorkflowStepId", "ActionName", "SortOrder") VALUES
    ('a11cb99e-1032-4275-89e4-eea8735b88c1', '89f85985-cbf2-4a06-a413-7e002d93dae6', 'Send', 0),
    ('72ee67fe-fc52-4702-8d71-ff0f97bb8770', '88aa1bd8-ad93-4205-a8bc-db145bed0e8f', 'Accept', 0),
    ('04c50948-3a7d-416d-a8c8-288dc19dfe17', '88aa1bd8-ad93-4205-a8bc-db145bed0e8f', 'Reject', 1),
    ('3182a8c7-5460-4347-8eb9-0c238b2c3c39', '17a38368-6971-4142-b3e5-7da203e5a0b1', 'Done', 0);

INSERT INTO "TemplateWorkflowTransitions" ("Id", "FromStepId", "ToStepId", "TemplateWorkflowStepActionId") VALUES
    ('364eded9-1e18-438c-a71c-23c6f8d2d7bc', '89f85985-cbf2-4a06-a413-7e002d93dae6', '88aa1bd8-ad93-4205-a8bc-db145bed0e8f', 'a11cb99e-1032-4275-89e4-eea8735b88c1'),
    ('ac598a39-1a6e-41ba-ac59-b171effa8e20', '88aa1bd8-ad93-4205-a8bc-db145bed0e8f', '17a38368-6971-4142-b3e5-7da203e5a0b1', '72ee67fe-fc52-4702-8d71-ff0f97bb8770'),
    ('c291de22-d26e-4d30-9638-ec5e1d7bdc35', '88aa1bd8-ad93-4205-a8bc-db145bed0e8f', '17a38368-6971-4142-b3e5-7da203e5a0b1', '04c50948-3a7d-416d-a8c8-288dc19dfe17');

INSERT INTO "TemplateWorkflowFields" ("Id", "TemplateWorkflowId", "Code", "Label", "DataType", "SortOrder") VALUES
    ('7991ff79-e5b0-441a-908c-25b5b7cdba7f', '9964db49-0027-4ba9-a231-20d75bf9690b', 'Employee', 'Employee', 'Reference', 0),
    ('46c27f39-75d6-4183-8038-78f9b2fd9ead', '9964db49-0027-4ba9-a231-20d75bf9690b', 'LeaveType', 'Leave type', 'Reference', 1),
    ('bf133fd7-0707-4b6d-a60a-a9fbabbe3ac6', '9964db49-0027-4ba9-a231-20d75bf9690b', 'StartDate', 'Start date', 'Date', 2),
    ('da38ea16-1885-446d-b456-e0ecfac6b299', '9964db49-0027-4ba9-a231-20d75bf9690b', 'EndDate', 'End date', 'Date', 3),
    ('65c79848-bd8c-418e-9a9c-03f8f5fac81c', '9964db49-0027-4ba9-a231-20d75bf9690b', 'DayCount', 'Day count', 'Decimal', 4),
    ('8eec90dc-1520-427d-98da-1988680955f3', '9964db49-0027-4ba9-a231-20d75bf9690b', 'CheckNote', 'Check note', 'Text', 5),
    ('019d3711-32c4-4464-9a87-6325c6197bbf', '9964db49-0027-4ba9-a231-20d75bf9690b', 'Outcome', 'Outcome', 'Text', 6);

-- How each step shows a field; one that is not listed on a step is hidden there.
-- Start (hidden: Check note, Outcome)
INSERT INTO "TemplateWorkflowStepFields" ("TemplateWorkflowStepId", "TemplateWorkflowFieldId", "Mode") VALUES
    ('89f85985-cbf2-4a06-a413-7e002d93dae6', '7991ff79-e5b0-441a-908c-25b5b7cdba7f', 'ReadOnly'), -- Employee
    ('89f85985-cbf2-4a06-a413-7e002d93dae6', '46c27f39-75d6-4183-8038-78f9b2fd9ead', 'Required'), -- Leave type
    ('89f85985-cbf2-4a06-a413-7e002d93dae6', 'bf133fd7-0707-4b6d-a60a-a9fbabbe3ac6', 'Required'), -- Start date
    ('89f85985-cbf2-4a06-a413-7e002d93dae6', 'da38ea16-1885-446d-b456-e0ecfac6b299', 'Required'), -- End date
    ('89f85985-cbf2-4a06-a413-7e002d93dae6', '65c79848-bd8c-418e-9a9c-03f8f5fac81c', 'ReadOnly'); -- Day count
-- Request Check (hidden: Outcome)
INSERT INTO "TemplateWorkflowStepFields" ("TemplateWorkflowStepId", "TemplateWorkflowFieldId", "Mode") VALUES
    ('88aa1bd8-ad93-4205-a8bc-db145bed0e8f', '7991ff79-e5b0-441a-908c-25b5b7cdba7f', 'ReadOnly'), -- Employee
    ('88aa1bd8-ad93-4205-a8bc-db145bed0e8f', '46c27f39-75d6-4183-8038-78f9b2fd9ead', 'ReadOnly'), -- Leave type
    ('88aa1bd8-ad93-4205-a8bc-db145bed0e8f', 'bf133fd7-0707-4b6d-a60a-a9fbabbe3ac6', 'ReadOnly'), -- Start date
    ('88aa1bd8-ad93-4205-a8bc-db145bed0e8f', 'da38ea16-1885-446d-b456-e0ecfac6b299', 'ReadOnly'), -- End date
    ('88aa1bd8-ad93-4205-a8bc-db145bed0e8f', '65c79848-bd8c-418e-9a9c-03f8f5fac81c', 'ReadOnly'), -- Day count
    ('88aa1bd8-ad93-4205-a8bc-db145bed0e8f', '8eec90dc-1520-427d-98da-1988680955f3', 'Editable'); -- Check note
-- Result
INSERT INTO "TemplateWorkflowStepFields" ("TemplateWorkflowStepId", "TemplateWorkflowFieldId", "Mode") VALUES
    ('17a38368-6971-4142-b3e5-7da203e5a0b1', '7991ff79-e5b0-441a-908c-25b5b7cdba7f', 'ReadOnly'), -- Employee
    ('17a38368-6971-4142-b3e5-7da203e5a0b1', '46c27f39-75d6-4183-8038-78f9b2fd9ead', 'ReadOnly'), -- Leave type
    ('17a38368-6971-4142-b3e5-7da203e5a0b1', 'bf133fd7-0707-4b6d-a60a-a9fbabbe3ac6', 'ReadOnly'), -- Start date
    ('17a38368-6971-4142-b3e5-7da203e5a0b1', 'da38ea16-1885-446d-b456-e0ecfac6b299', 'ReadOnly'), -- End date
    ('17a38368-6971-4142-b3e5-7da203e5a0b1', '65c79848-bd8c-418e-9a9c-03f8f5fac81c', 'ReadOnly'), -- Day count
    ('17a38368-6971-4142-b3e5-7da203e5a0b1', '8eec90dc-1520-427d-98da-1988680955f3', 'ReadOnly'), -- Check note
    ('17a38368-6971-4142-b3e5-7da203e5a0b1', '019d3711-32c4-4464-9a87-6325c6197bbf', 'ReadOnly'); -- Outcome

COMMIT TRANSACTION;
