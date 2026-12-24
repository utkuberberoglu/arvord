/* Inventory: activities with companies and leads (user decision 2026-10-26). One small table, process.CompanyActivity -
   a call, a visit, an email, a note or a task with a customer, a supplier or a lead not converted yet - and its list of
   kinds, process.ActivityType; the core has just made them. Here, on every database:
   1. a type's name is unique among those not deleted; the first ones when there are none: Call, Visit, Email, Note, Task;
   2. an activity is with a company or a lead; a person or an opportunity needs the company, and is that company's person
      or opportunity.
   No number changes. Runs once. */

-- 1. types
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_ActivityType_ActiveName' AND object_id = OBJECT_ID(N'process.ActivityType'))
    EXEC (N'CREATE UNIQUE INDEX UQ_ActivityType_ActiveName ON process.ActivityType (Name) WHERE IsDeleted = 0');
IF NOT EXISTS (SELECT 1 FROM process.ActivityType)
    INSERT INTO process.ActivityType (Id, Name, IsDeleted, CreatedAt)
    SELECT NEWID(), t.Name, 0, SYSUTCDATETIME()
    FROM (VALUES (N'Call'), (N'Visit'), (N'Email'), (N'Note'), (N'Task')) t (Name);

-- 2. activities
IF OBJECT_ID(N'process.CK_CompanyActivity_With', N'C') IS NULL
    EXEC (N'ALTER TABLE process.CompanyActivity ADD CONSTRAINT CK_CompanyActivity_With CHECK (CompanyId IS NOT NULL OR LeadId IS NOT NULL)');
IF OBJECT_ID(N'process.CK_CompanyActivity_Company', N'C') IS NULL
    EXEC (N'ALTER TABLE process.CompanyActivity ADD CONSTRAINT CK_CompanyActivity_Company
            CHECK ((ContactId IS NULL AND OpportunityId IS NULL) OR CompanyId IS NOT NULL)');
IF OBJECT_ID(N'process.FK_CompanyActivity_ContactOfCompany', N'F') IS NULL
    EXEC (N'ALTER TABLE process.CompanyActivity ADD CONSTRAINT FK_CompanyActivity_ContactOfCompany
            FOREIGN KEY (CompanyId, ContactId) REFERENCES process.CompanyContact (CompanyId, ContactId)');
IF OBJECT_ID(N'process.FK_CompanyActivity_OpportunityOfCompany', N'F') IS NULL
    EXEC (N'ALTER TABLE process.CompanyActivity ADD CONSTRAINT FK_CompanyActivity_OpportunityOfCompany
            FOREIGN KEY (OpportunityId, CompanyId) REFERENCES process.Opportunity (Id, CompanyId)');
