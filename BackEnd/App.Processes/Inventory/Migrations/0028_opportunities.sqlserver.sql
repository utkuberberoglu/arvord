/* Inventory: leads and opportunities (user decision 2026-10-26). The core has just made process.Lead (a possible customer
   not qualified yet; what it became is on it), process.LeadSource, process.Opportunity, process.OpportunityStage (one
   pipeline; won and lost come from the stage's kind), process.OpportunityStageChange (who moved it into which stage, when)
   and process.OpportunityLostReason, and Sale.OpportunityId. Here, on every database:
   1. a stage's kind is Open, Won or Lost, its default probability 0-100, its name unique among those not deleted; the
      first pipeline when there is none: Prospecting 10, Qualification 20, Proposal 50, Negotiation 80, Won 100, Lost 0;
   2. the names of the sources and the lost reasons unique among those not deleted; the first ones when there are none;
   3. an opportunity's amount is not negative and has a currency, its probability is 0-100, its person is a person of its
      company; (Id, CompanyId) is the key that whatever points to an opportunity of the same company uses;
   4. a lead has a last name or a company name; a dropped lead converted to nothing; a converted person and opportunity
      belong to the converted company;
   5. a sale's opportunity is one of its company's.
   No number changes. Runs once. */

-- 1. stages
IF OBJECT_ID(N'process.CK_OpportunityStage_Kind', N'C') IS NULL
    EXEC (N'ALTER TABLE process.OpportunityStage ADD CONSTRAINT CK_OpportunityStage_Kind CHECK (Kind IN (N''Open'', N''Won'', N''Lost''))');
IF OBJECT_ID(N'process.CK_OpportunityStage_Probability', N'C') IS NULL
    EXEC (N'ALTER TABLE process.OpportunityStage ADD CONSTRAINT CK_OpportunityStage_Probability
            CHECK (DefaultProbability IS NULL OR DefaultProbability BETWEEN 0 AND 100)');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_OpportunityStage_ActiveName' AND object_id = OBJECT_ID(N'process.OpportunityStage'))
    EXEC (N'CREATE UNIQUE INDEX UQ_OpportunityStage_ActiveName ON process.OpportunityStage (Name) WHERE IsDeleted = 0');
IF NOT EXISTS (SELECT 1 FROM process.OpportunityStage)
    INSERT INTO process.OpportunityStage (Id, Name, SortOrder, Kind, DefaultProbability, IsDeleted, CreatedAt)
    SELECT NEWID(), s.Name, s.SortOrder, s.Kind, s.Probability, 0, SYSUTCDATETIME()
    FROM (VALUES (N'Prospecting', 1, N'Open', 10), (N'Qualification', 2, N'Open', 20), (N'Proposal', 3, N'Open', 50),
                 (N'Negotiation', 4, N'Open', 80), (N'Won', 5, N'Won', 100), (N'Lost', 6, N'Lost', 0)) s (Name, SortOrder, Kind, Probability);

-- 2. sources and lost reasons
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_LeadSource_ActiveName' AND object_id = OBJECT_ID(N'process.LeadSource'))
    EXEC (N'CREATE UNIQUE INDEX UQ_LeadSource_ActiveName ON process.LeadSource (Name) WHERE IsDeleted = 0');
IF NOT EXISTS (SELECT 1 FROM process.LeadSource)
    INSERT INTO process.LeadSource (Id, Name, IsDeleted, CreatedAt)
    SELECT NEWID(), s.Name, 0, SYSUTCDATETIME()
    FROM (VALUES (N'Web'), (N'Referral'), (N'Trade show'), (N'Phone'), (N'Email'), (N'Partner'), (N'Other')) s (Name);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_OpportunityLostReason_ActiveName' AND object_id = OBJECT_ID(N'process.OpportunityLostReason'))
    EXEC (N'CREATE UNIQUE INDEX UQ_OpportunityLostReason_ActiveName ON process.OpportunityLostReason (Name) WHERE IsDeleted = 0');
IF NOT EXISTS (SELECT 1 FROM process.OpportunityLostReason)
    INSERT INTO process.OpportunityLostReason (Id, Name, IsDeleted, CreatedAt)
    SELECT NEWID(), s.Name, 0, SYSUTCDATETIME()
    FROM (VALUES (N'Price'), (N'Competitor'), (N'No budget'), (N'No decision'), (N'Timing'), (N'Other')) s (Name);

-- 3. opportunities
IF OBJECT_ID(N'process.CK_Opportunity_Amount', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Opportunity ADD CONSTRAINT CK_Opportunity_Amount
            CHECK (EstimatedAmount IS NULL OR (EstimatedAmount >= 0 AND CurrencyId IS NOT NULL))');
IF OBJECT_ID(N'process.CK_Opportunity_Probability', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Opportunity ADD CONSTRAINT CK_Opportunity_Probability CHECK (Probability IS NULL OR Probability BETWEEN 0 AND 100)');
IF OBJECT_ID(N'process.FK_Opportunity_ContactOfCompany', N'F') IS NULL
    EXEC (N'ALTER TABLE process.Opportunity ADD CONSTRAINT FK_Opportunity_ContactOfCompany
            FOREIGN KEY (CompanyId, ContactId) REFERENCES process.CompanyContact (CompanyId, ContactId)');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_Opportunity_Id_CompanyId' AND object_id = OBJECT_ID(N'process.Opportunity'))
    EXEC (N'CREATE UNIQUE INDEX UQ_Opportunity_Id_CompanyId ON process.Opportunity (Id, CompanyId)');

-- 4. leads
IF OBJECT_ID(N'process.CK_Lead_Name', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Lead ADD CONSTRAINT CK_Lead_Name CHECK (LastName IS NOT NULL OR CompanyName IS NOT NULL)');
IF OBJECT_ID(N'process.CK_Lead_Disqualified', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Lead ADD CONSTRAINT CK_Lead_Disqualified
            CHECK (DisqualifiedAt IS NULL OR (ConvertedCompanyId IS NULL AND ConvertedContactId IS NULL AND ConvertedOpportunityId IS NULL))');
IF OBJECT_ID(N'process.CK_Lead_Converted', N'C') IS NULL
    EXEC (N'ALTER TABLE process.Lead ADD CONSTRAINT CK_Lead_Converted
            CHECK ((ConvertedContactId IS NULL AND ConvertedOpportunityId IS NULL) OR ConvertedCompanyId IS NOT NULL)');
IF OBJECT_ID(N'process.FK_Lead_ContactOfCompany', N'F') IS NULL
    EXEC (N'ALTER TABLE process.Lead ADD CONSTRAINT FK_Lead_ContactOfCompany
            FOREIGN KEY (ConvertedCompanyId, ConvertedContactId) REFERENCES process.CompanyContact (CompanyId, ContactId)');
IF OBJECT_ID(N'process.FK_Lead_OpportunityOfCompany', N'F') IS NULL
    EXEC (N'ALTER TABLE process.Lead ADD CONSTRAINT FK_Lead_OpportunityOfCompany
            FOREIGN KEY (ConvertedOpportunityId, ConvertedCompanyId) REFERENCES process.Opportunity (Id, CompanyId)');

-- 5. a sale's opportunity
IF OBJECT_ID(N'process.FK_Sale_OpportunityOfCompany', N'F') IS NULL
    EXEC (N'ALTER TABLE process.Sale ADD CONSTRAINT FK_Sale_OpportunityOfCompany
            FOREIGN KEY (OpportunityId, CompanyId) REFERENCES process.Opportunity (Id, CompanyId)');
