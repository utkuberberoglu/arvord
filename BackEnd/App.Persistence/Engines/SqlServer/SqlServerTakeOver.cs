using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging;

namespace App.Persistence.Engines.SqlServer
{
    /// <summary>
    /// Taking over a SQL Server database made before the schema came from the model (db/legacy: schema.sql + migrations, schema
    /// version 55; 2026-11-02): once, at start, in one transaction. Its schema is already the Baseline migration's but for
    /// two things, which are changed here: its 25 UNIQUE constraints become unique indexes of the same name and columns (the
    /// model's own kind; the four keys that point to them are dropped and made again around it), and dbo.SchemaVersions goes
    /// (EF's __EFMigrationsHistory says the version now). Then the Baseline is recorded as applied.
    /// </summary>
    internal static class SqlServerTakeOver
    {
        public static void Run(AppDbContext db, ILogger logger)
        {
            var history = db.GetService<IHistoryRepository>();
            if (history.Exists() || !db.Database.CanConnect())
                return; // already the model's (a database it cannot open is left to Migrate, which says why)
            if (Scalar(db, "SELECT OBJECT_ID(N'dbo.SchemaVersions', N'U')") is null)
            {
                if (Convert.ToInt32(Scalar(db, "SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0 AND name <> N'sysdiagrams'")) > 0)
                    throw new InvalidOperationException("The database has tables, but neither __EFMigrationsHistory nor dbo.SchemaVersions: "
                        + "ConnectionStrings:Database must name an empty database or this product's own.");
                return; // empty: Migrate makes everything
            }
            var version = Convert.ToInt32(Scalar(db, "SELECT MAX(Version) FROM dbo.SchemaVersions"));
            if (version != 55)
                throw new InvalidOperationException($"The database is at schema version {version}. Bring it to 55 first with db/legacy/migrations "
                    + "(0001 to 0055, in order, with sqlcmd -I), then start the API again; from there it upgrades itself.");

            using var transaction = db.Database.BeginTransaction();
            // Two APIs starting at once: the second waits here and then finds the work done.
            Scalar(db, "DECLARE @r INT; EXEC @r = sp_getapplock @Resource = N'bpm:takeover', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = -1; SELECT @r");
            if (Scalar(db, "SELECT OBJECT_ID(N'dbo.SchemaVersions', N'U')") is null)
                return;
            db.Database.ExecuteSqlRaw(Sql);
            db.Database.ExecuteSqlRaw(history.GetCreateIfNotExistsScript());
            db.Database.ExecuteSqlRaw(history.GetInsertScript(new HistoryRow(db.Database.GetMigrations().First(), ProductInfo.GetVersion())));
            transaction.Commit();
            logger.LogWarning("Database (SqlServer): taken over at schema version 55; from now on the API applies its migrations itself.");
        }

        private static object? Scalar(AppDbContext db, string sql) => DatabaseEngine.Scalar(db, sql);

        private const string Sql = """
            IF OBJECT_ID(N'dbo.FK_ProjBoardColumnStatuses_Column', N'F') IS NOT NULL ALTER TABLE dbo.ProjectBoardColumnStatuses DROP CONSTRAINT FK_ProjBoardColumnStatuses_Column;
            IF OBJECT_ID(N'dbo.FK_ProjTicketFieldValues_Option', N'F') IS NOT NULL ALTER TABLE dbo.ProjectTicketFieldValues DROP CONSTRAINT FK_ProjTicketFieldValues_Option;
            IF OBJECT_ID(N'dbo.FK_ProjTicketTypes_Workflow', N'F') IS NOT NULL ALTER TABLE dbo.ProjectTicketTypes DROP CONSTRAINT FK_ProjTicketTypes_Workflow;
            IF OBJECT_ID(N'dbo.FK_ProjTickets_Sprint', N'F') IS NOT NULL ALTER TABLE dbo.ProjectTickets DROP CONSTRAINT FK_ProjTickets_Sprint;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_ChanMembers_User' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.ChannelMembers'))
            BEGIN ALTER TABLE dbo.ChannelMembers DROP CONSTRAINT UQ_ChanMembers_User; CREATE UNIQUE INDEX UQ_ChanMembers_User ON dbo.ChannelMembers (ChannelId, UserId); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_ChanMsgReactions_Emoji' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.ChannelMessageReactions'))
            BEGIN ALTER TABLE dbo.ChannelMessageReactions DROP CONSTRAINT UQ_ChanMsgReactions_Emoji; CREATE UNIQUE INDEX UQ_ChanMsgReactions_Emoji ON dbo.ChannelMessageReactions (ChannelMessageId, UserId, Emoji); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_ChanMessages_Number' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.ChannelMessages'))
            BEGIN ALTER TABLE dbo.ChannelMessages DROP CONSTRAINT UQ_ChanMessages_Number; CREATE UNIQUE INDEX UQ_ChanMessages_Number ON dbo.ChannelMessages (ChannelId, Number); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_Meetings_Message' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.Meetings'))
            BEGIN ALTER TABLE dbo.Meetings DROP CONSTRAINT UQ_Meetings_Message; CREATE UNIQUE INDEX UQ_Meetings_Message ON dbo.Meetings (ChannelMessageId); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_Permissions_CodeScope' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.Permissions'))
            BEGIN ALTER TABLE dbo.Permissions DROP CONSTRAINT UQ_Permissions_CodeScope; CREATE UNIQUE INDEX UQ_Permissions_CodeScope ON dbo.Permissions (Code, TemplateWorkflowId, ProjectId); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_ProjBoardColumns_IdProject' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.ProjectBoardColumns'))
            BEGIN ALTER TABLE dbo.ProjectBoardColumns DROP CONSTRAINT UQ_ProjBoardColumns_IdProject; CREATE UNIQUE INDEX UQ_ProjBoardColumns_IdProject ON dbo.ProjectBoardColumns (Id, ProjectId); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_ProjBoardColumns_Name' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.ProjectBoardColumns'))
            BEGIN ALTER TABLE dbo.ProjectBoardColumns DROP CONSTRAINT UQ_ProjBoardColumns_Name; CREATE UNIQUE INDEX UQ_ProjBoardColumns_Name ON dbo.ProjectBoardColumns (ProjectId, Name); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_ProjSprints_IdProject' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.ProjectSprints'))
            BEGIN ALTER TABLE dbo.ProjectSprints DROP CONSTRAINT UQ_ProjSprints_IdProject; CREATE UNIQUE INDEX UQ_ProjSprints_IdProject ON dbo.ProjectSprints (Id, ProjectId); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_ProjTicketChanges_Number' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.ProjectTicketChanges'))
            BEGIN ALTER TABLE dbo.ProjectTicketChanges DROP CONSTRAINT UQ_ProjTicketChanges_Number; CREATE UNIQUE INDEX UQ_ProjTicketChanges_Number ON dbo.ProjectTicketChanges (ProjectTicketId, Number); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_ProjTicketLinks_Link' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.ProjectTicketLinks'))
            BEGIN ALTER TABLE dbo.ProjectTicketLinks DROP CONSTRAINT UQ_ProjTicketLinks_Link; CREATE UNIQUE INDEX UQ_ProjTicketLinks_Link ON dbo.ProjectTicketLinks (SourceTicketId, TargetTicketId, TicketLinkTypeId); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_ProjTickets_Number' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.ProjectTickets'))
            BEGIN ALTER TABLE dbo.ProjectTickets DROP CONSTRAINT UQ_ProjTickets_Number; CREATE UNIQUE INDEX UQ_ProjTickets_Number ON dbo.ProjectTickets (ProjectId, Number); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_Projects_Code' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.Projects'))
            BEGIN ALTER TABLE dbo.Projects DROP CONSTRAINT UQ_Projects_Code; CREATE UNIQUE INDEX UQ_Projects_Code ON dbo.Projects (Code); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_TplWfGroups_Name' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.TemplateWorkflowGroups'))
            BEGIN ALTER TABLE dbo.TemplateWorkflowGroups DROP CONSTRAINT UQ_TplWfGroups_Name; CREATE UNIQUE INDEX UQ_TplWfGroups_Name ON dbo.TemplateWorkflowGroups (Name); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_TplWfRelations_Pair' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.TemplateWorkflowRelations'))
            BEGIN ALTER TABLE dbo.TemplateWorkflowRelations DROP CONSTRAINT UQ_TplWfRelations_Pair; CREATE UNIQUE INDEX UQ_TplWfRelations_Pair ON dbo.TemplateWorkflowRelations (ParentTemplateWorkflowStepId, ChildTemplateWorkflowId); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_TplWfStepActs_StepAction' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.TemplateWorkflowStepActions'))
            BEGIN ALTER TABLE dbo.TemplateWorkflowStepActions DROP CONSTRAINT UQ_TplWfStepActs_StepAction; CREATE UNIQUE INDEX UQ_TplWfStepActs_StepAction ON dbo.TemplateWorkflowStepActions (TemplateWorkflowStepId, ActionName); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_TplWfVersions_Number' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.TemplateWorkflowVersions'))
            BEGIN ALTER TABLE dbo.TemplateWorkflowVersions DROP CONSTRAINT UQ_TplWfVersions_Number; CREATE UNIQUE INDEX UQ_TplWfVersions_Number ON dbo.TemplateWorkflowVersions (TemplateWorkflowId, Number); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_TemplateWorkflows_Name' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.TemplateWorkflows'))
            BEGIN ALTER TABLE dbo.TemplateWorkflows DROP CONSTRAINT UQ_TemplateWorkflows_Name; CREATE UNIQUE INDEX UQ_TemplateWorkflows_Name ON dbo.TemplateWorkflows (Name); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_TicketFieldOptions_FieldId' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.TicketFieldOptions'))
            BEGIN ALTER TABLE dbo.TicketFieldOptions DROP CONSTRAINT UQ_TicketFieldOptions_FieldId; CREATE UNIQUE INDEX UQ_TicketFieldOptions_FieldId ON dbo.TicketFieldOptions (TicketFieldId, Id); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_TicketWfTransitions_FromName' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.TicketWorkflowTransitions'))
            BEGIN ALTER TABLE dbo.TicketWorkflowTransitions DROP CONSTRAINT UQ_TicketWfTransitions_FromName; CREATE UNIQUE INDEX UQ_TicketWfTransitions_FromName ON dbo.TicketWorkflowTransitions (TicketWorkflowId, FromStatusId, Name); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_TicketWfTransitions_FromTo' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.TicketWorkflowTransitions'))
            BEGIN ALTER TABLE dbo.TicketWorkflowTransitions DROP CONSTRAINT UQ_TicketWfTransitions_FromTo; CREATE UNIQUE INDEX UQ_TicketWfTransitions_FromTo ON dbo.TicketWorkflowTransitions (TicketWorkflowId, FromStatusId, ToStatusId); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_TicketWorkflows_IdProject' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.TicketWorkflows'))
            BEGIN ALTER TABLE dbo.TicketWorkflows DROP CONSTRAINT UQ_TicketWorkflows_IdProject; CREATE UNIQUE INDEX UQ_TicketWorkflows_IdProject ON dbo.TicketWorkflows (Id, ProjectId); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_UserDevices_Token' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.UserDevices'))
            BEGIN ALTER TABLE dbo.UserDevices DROP CONSTRAINT UQ_UserDevices_Token; CREATE UNIQUE INDEX UQ_UserDevices_Token ON dbo.UserDevices (Token); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_Users_Email' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.Users'))
            BEGIN ALTER TABLE dbo.Users DROP CONSTRAINT UQ_Users_Email; CREATE UNIQUE INDEX UQ_Users_Email ON dbo.Users (Email); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_WfInstances_RequestNumber' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'dbo.WorkflowInstances'))
            BEGIN ALTER TABLE dbo.WorkflowInstances DROP CONSTRAINT UQ_WfInstances_RequestNumber; CREATE UNIQUE INDEX UQ_WfInstances_RequestNumber ON dbo.WorkflowInstances (RequestNumber); END;
            IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_DataModels_TableName' AND type = 'UQ' AND parent_object_id = OBJECT_ID(N'process.DataModels'))
            BEGIN ALTER TABLE process.DataModels DROP CONSTRAINT UQ_DataModels_TableName; CREATE UNIQUE INDEX UQ_DataModels_TableName ON process.DataModels (TableName); END;
            ALTER TABLE dbo.ProjectBoardColumnStatuses ADD CONSTRAINT FK_ProjBoardColumnStatuses_Column FOREIGN KEY (ProjectBoardColumnId, ProjectId) REFERENCES dbo.ProjectBoardColumns (Id, ProjectId);
            ALTER TABLE dbo.ProjectTicketFieldValues ADD CONSTRAINT FK_ProjTicketFieldValues_Option FOREIGN KEY (TicketFieldId, TicketFieldOptionId) REFERENCES dbo.TicketFieldOptions (TicketFieldId, Id);
            ALTER TABLE dbo.ProjectTicketTypes ADD CONSTRAINT FK_ProjTicketTypes_Workflow FOREIGN KEY (TicketWorkflowId, ProjectId) REFERENCES dbo.TicketWorkflows (Id, ProjectId);
            ALTER TABLE dbo.ProjectTickets ADD CONSTRAINT FK_ProjTickets_Sprint FOREIGN KEY (ProjectSprintId, ProjectId) REFERENCES dbo.ProjectSprints (Id, ProjectId);
            DROP TABLE dbo.SchemaVersions;
            """;
    }
}
