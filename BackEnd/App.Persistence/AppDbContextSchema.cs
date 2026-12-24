using App.Application.Features.Processes;
using App.Domain.Entities;
using App.Persistence.Engines;
using App.Persistence.ProcessData;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Repositories
{
    /// <summary>
    /// The schema as the database has it, beyond the relationships (AppDbContext.cs): every length, precision, named default,
    /// check, index and filter. Written once for every database: the engine (e) gives the few pieces that differ - a new
    /// id, the moment now, yes/no, text - and turns the checks and filters ([Name], 'text', {false}) into its own SQL.
    /// A unique index without a filter says HasFilter(null): EF would add IS NOT NULL on SQL Server, and a key may point to
    /// it. "Was a UNIQUE constraint": so until 2026-11-02 (SqlServerTakeOver turns an older database's into these indexes).
    /// A change to the schema is made here (or in AppDbContext.cs), then each database's migration is generated from it
    /// (CLAUDE.md "When changing the schema").
    /// </summary>
    public abstract partial class AppDbContext
    {
        // The three keys the database itself follows on a delete (ON DELETE CASCADE); every other key refuses it (NO ACTION).
        private static readonly HashSet<string> CascadingKeys = ["FK_Assignees_Assignment", "FK_Permissions_Project", "FK_Permissions_TemplateWorkflow"];

        private void ConfigureSchema(ModelBuilder b)
        {
            var e = Engine;

            b.Entity<Actor>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_Actors_Type", e.Sql("[ActorType] IN ('User', 'Timer', 'Schedule', 'Assistant', 'SubProcesses')"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_Actors_Id");
                t.Property(x => x.Actortype).HasMaxLength(20);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_Actors_CreatedAt");
                t.HasIndex(x => x.Actortype, "UQ_Actors_OneTimer").IsUnique().HasFilter(e.Sql("[ActorType] = 'Timer'"));
            });

            b.Entity<Assignee>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_Assignees_Target", e.Sql("([AssigneeType] = 'User' AND [UserId] IS NOT NULL AND [PositionId] IS NULL AND [DepartmentId] IS NULL) OR ([AssigneeType] = 'Position' AND [UserId] IS NULL AND [PositionId] IS NOT NULL AND [DepartmentId] IS NULL) OR ([AssigneeType] IN ('Department', 'DepartmentTree', 'DepartmentManager') AND [UserId] IS NULL AND [PositionId] IS NULL AND [DepartmentId] IS NOT NULL) OR ([AssigneeType] IN ('InitiatorManager', 'Initiator', 'Everyone') AND [UserId] IS NULL AND [PositionId] IS NULL AND [DepartmentId] IS NULL)"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_Assignees_Id");
                t.Property(x => x.Assigneetype).HasMaxLength(30);
                t.Property(x => x.Isexcluded).HasDefault(e.Sql("{false}"), "DF_Assignees_IsExcluded");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_Assignees_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Userid, "IX_Assignees_User");
                t.HasIndex(x => new { x.Assignmentid, x.Assigneetype, x.Userid, x.Positionid, x.Departmentid }, "UQ_Assignees_Target").IsUnique().HasFilter(null);
                t.HasOne<Department>().WithMany().HasForeignKey(x => x.Departmentid).HasConstraintName("FK_Assignees_Department").OnDelete(DeleteBehavior.ClientNoAction);
                t.HasOne<Position>().WithMany().HasForeignKey(x => x.Positionid).HasConstraintName("FK_Assignees_Position").OnDelete(DeleteBehavior.ClientNoAction);
                t.HasOne<User>().WithMany().HasForeignKey(x => x.Userid).HasConstraintName("FK_Assignees_User").OnDelete(DeleteBehavior.ClientNoAction);
            });

            // The assistant's computers (2026-11-07): the key's SHA-256 in hex, the chosen Ollama model, the switch.
            b.Entity<AssistantMachine>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_AsstMachines_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Keyhash).HasMaxLength(64);
                t.Property(x => x.Model).HasMaxLength(200);
                t.Property(x => x.Ison).HasDefault(e.Sql("{true}"), "DF_AsstMachines_IsOn");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_AsstMachines_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
            });

            // The business calendar (2026-11-15): the company's one row with its time zone (an IANA id), the working week's
            // ranges (00:00 as an end is midnight), the holidays (an eve: off from OffFrom on its first day).
            b.Entity<BusinessCalendar>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_BizCalendars_Id");
                t.Property(x => x.Timezone).HasMaxLength(64);
                t.Property(x => x.Updatedat).HasPrecision(0);
            });

            // The company's settings (2026-12-06): its one row - the language every screen shows (Languages.All).
            b.Entity<CompanySetting>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_CompanySettings_Language", e.Sql($"[Language] IN ({string.Join(", ", Languages.All.Select(l => $"'{l.Code}'"))})"));
                    x.HasCheckConstraint("CK_CompanySettings_CodeHostKind",
                        e.Sql($"[CodeHostKind] IS NULL OR [CodeHostKind] IN ({string.Join(", ", CodeHostKinds.All.Select(k => $"'{k}'"))})"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_CompanySettings_Id");
                t.Property(x => x.Language).HasMaxLength(10).HasDefault(e.Sql($"'{Languages.English}'"), "DF_CompanySettings_Language");
                t.Property(x => x.Codehostkind).HasMaxLength(20);
                t.Property(x => x.Codehostsecret).HasMaxLength(1000);
                t.Property(x => x.Updatedat).HasPrecision(0);
            });

            b.Entity<CodeItem>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_CodeItems_Kind", e.Sql($"[Kind] IN ({string.Join(", ", CodeItemKinds.All.Select(k => $"'{k}'"))})"));
                    x.HasCheckConstraint("CK_CodeItems_State", e.Sql($"[State] IS NULL OR [State] IN ({string.Join(", ", CodeRequestStates.All.Select(k => $"'{k}'"))})"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_CodeItems_Id");
                t.Property(x => x.Kind).HasMaxLength(10);
                t.Property(x => x.Repository).HasMaxLength(300);
                t.Property(x => x.Ref).HasMaxLength(300);
                t.Property(x => x.Title).HasMaxLength(500);
                t.Property(x => x.Url).HasMaxLength(1000);
                t.Property(x => x.Author).HasMaxLength(200);
                t.Property(x => x.State).HasMaxLength(10);
                t.Property(x => x.Sourcebranch).HasMaxLength(300);
                t.Property(x => x.Targetbranch).HasMaxLength(300);
                t.Property(x => x.At).HasPrecision(0);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_CodeItems_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Kind, x.Repository, x.Ref }, "UQ_CodeItems_Ref").IsUnique().HasFilter(null);
            });

            b.Entity<ProjectTicketCodeItem>(t =>
            {
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTicketCodeItems_CreatedAt");
                t.HasIndex(x => x.Codeitemid, "IX_ProjTicketCodeItems_Item");
            });

            b.Entity<BusinessCalendarHour>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_BizCalHours_Weekday", e.Sql("[Weekday] IN ('Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday')"));
                    x.HasCheckConstraint("CK_BizCalHours_Range", e.Sql("[StartTime] < [EndTime] OR [EndTime] = '00:00:00'"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_BizCalHours_Id");
                t.Property(x => x.Weekday).HasMaxLength(9);
                t.Property(x => x.Starttime).HasPrecision(0);
                t.Property(x => x.Endtime).HasPrecision(0);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_BizCalHours_CreatedAt");
            });

            b.Entity<BusinessCalendarHoliday>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_BizCalHolidays_Days", e.Sql("[FirstDay] <= [LastDay]"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_BizCalHolidays_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Offfrom).HasPrecision(0);
                t.Property(x => x.Everyyear).HasDefault(e.Sql("{false}"), "DF_BizCalHolidays_EveryYear");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_BizCalHolidays_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
            });

            b.Entity<Assignment>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_Assignments_Id");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_Assignments_CreatedAt");
            });

            b.Entity<AuditLog>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_AuditLogs_Changes", e.Sql("[Changes] IS NULL OR ISJSON([Changes]) = 1"));
                    x.HasCheckConstraint("CK_AuditLogs_Operation", e.Sql("[Operation] IN ('Added', 'Modified', 'Deleted')"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_AuditLogs_Id");
                t.Property(x => x.Createdat).HasPrecision(3);
                t.Property(x => x.Tablename).HasMaxLength(128);
                t.Property(x => x.Operation).HasMaxLength(10);
                t.HasIndex(x => x.Actorid, "IX_AuditLogs_Actor");
                t.HasIndex(x => x.Createdat, "IX_AuditLogs_CreatedAt");
                t.HasIndex(x => new { x.Tablename, x.Rowid }, "IX_AuditLogs_Row");
                t.HasOne<Actor>().WithMany().HasForeignKey(x => x.Actorid).HasConstraintName("FK_AuditLogs_Actor").OnDelete(DeleteBehavior.ClientNoAction);
            });

            b.Entity<ChannelMember>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ChanMembers_LastReadNumber", e.Sql("[LastReadNumber] >= 0"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ChanMembers_Id");
                t.Property(x => x.Lastreadnumber).HasDefault("0", "DF_ChanMembers_LastReadNumber");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ChanMembers_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.Property(x => x.Mutedat).HasPrecision(0);
                t.HasIndex(x => x.Userid, "IX_ChanMembers_User");
                t.HasIndex(x => new { x.Channelid, x.Userid }, "UQ_ChanMembers_User").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<ChannelMessageFile>(t =>
            {
                t.HasIndex(x => x.Channelmessageid, "IX_ChanMsgFiles_Message");
            });

            b.Entity<ChannelMessageMention>(t =>
            {
                t.HasIndex(x => x.Userid, "IX_ChanMsgMentions_User");
            });

            b.Entity<ChannelMessageReaction>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ChanMsgReactions_Id");
                t.Property(x => x.Emoji).HasMaxLength(32).UseCollation(e.CaseSensitiveCollation);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ChanMsgReactions_CreatedAt");
                t.HasIndex(x => new { x.Channelmessageid, x.Userid, x.Emoji }, "UQ_ChanMsgReactions_Emoji").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<ChannelMessageVersion>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ChanMsgVersions_Id");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ChanMsgVersions_CreatedAt");
                t.HasIndex(x => x.Channelmessageid, "IX_ChanMsgVersions_Message");
            });

            b.Entity<ChannelMessage>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ChanMessages_Number", e.Sql("[Number] > 0"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ChanMessages_Id");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_ChanMessages_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ChanMessages_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.Property(x => x.Pinnedat).HasPrecision(0);
                t.HasIndex(x => x.Parentmessageid, "IX_ChanMessages_Parent").HasFilter(e.Sql("[ParentMessageId] IS NOT NULL"));
                t.HasIndex(x => new { x.Channelid, x.Number }, "UQ_ChanMessages_Number").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<Channel>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_Channels_Assignment", e.Sql("([Kind] = 'Private' AND [AssignmentId] IS NOT NULL) OR ([Kind] <> 'Private' AND [AssignmentId] IS NULL)"));
                    x.HasCheckConstraint("CK_Channels_Kind", e.Sql("[Kind] IN ('Public', 'Private', 'Direct', 'Assistant')"));
                    x.HasCheckConstraint("CK_Channels_Name", e.Sql("([Kind] IN ('Direct', 'Assistant') AND [Name] IS NULL) OR ([Kind] NOT IN ('Direct', 'Assistant') AND [Name] IS NOT NULL)"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_Channels_Id");
                t.Property(x => x.Kind).HasMaxLength(20);
                t.Property(x => x.Name).HasMaxLength(80);
                t.Property(x => x.Topic).HasMaxLength(250);
                t.Property(x => x.Archivedat).HasPrecision(0);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_Channels_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Name, "UQ_Channels_Name").IsUnique().HasFilter(e.Sql("[Name] IS NOT NULL"));
            });

            b.Entity<Delegation>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_Delegations_DateRange", e.Sql("[EndDate] > [StartDate]"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_Delegations_Id");
                t.Property(x => x.Fromuserid).HasColumnName("FromUserId");
                t.Property(x => x.Startdate).HasPrecision(0);
                t.Property(x => x.Enddate).HasPrecision(0);
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_Delegations_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_Delegations_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
            });

            b.Entity<Department>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_Departments_RootHasNoParent", e.Sql("[IsRoot] = {false} OR [ParentDepartmentId] IS NULL"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_Departments_Id");
                t.Property(x => x.Name).HasMaxLength(200);
                t.Property(x => x.Parentdepartmentid).HasColumnName("ParentDepartmentId");
                t.Property(x => x.Manageruserid).HasColumnName("ManagerUserId");
                t.Property(x => x.Isroot).HasDefault(e.Sql("{false}"), "DF_Departments_IsRoot");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_Departments_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_Departments_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Name, "UQ_Departments_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
                t.HasIndex(x => x.Isroot, "UQ_Departments_Root").IsUnique().HasFilter(e.Sql("[IsRoot] = {true}"));
            });

            b.Entity<UploadedFile>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_Files_Size", e.Sql("[Size] > 0"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_Files_Id");
                t.Property(x => x.Sha256).HasMaxLength(32).IsFixedLength();
                t.Property(x => x.Contenttype).HasMaxLength(100);
                t.Property(x => x.Filename).HasMaxLength(260);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_Files_CreatedAt");
                t.HasIndex(x => x.Sha256, "IX_Files_Sha256");
                t.HasOne<Actor>().WithMany().HasForeignKey(x => x.Actorid).HasConstraintName("FK_Files_Actor").OnDelete(DeleteBehavior.ClientNoAction);
            });

            b.Entity<MeetingParticipant>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_MeetingParts_Left", e.Sql("[LeftAt] IS NULL OR [LeftAt] >= [JoinedAt]"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_MeetingParts_Id");
                t.Property(x => x.Joinedat).HasPrecision(0).HasDefault(e.UtcNow, "DF_MeetingParts_JoinedAt");
                t.Property(x => x.Leftat).HasPrecision(0);
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Meetingid, "IX_MeetingParts_Meeting");
            });

            b.Entity<Meeting>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_Meetings_Id");
                t.Property(x => x.Endedat).HasPrecision(0);
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Channelmessageid, "UQ_Meetings_Message").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<NotificationRead>(t =>
            {
                t.Property(x => x.Readat).HasPrecision(0);
            });

            b.Entity<Permission>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_Permissions_OneScope", e.Sql("[TemplateWorkflowId] IS NULL OR [ProjectId] IS NULL"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_Permissions_Id");
                t.Property(x => x.Code).HasMaxLength(100);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_Permissions_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Code, x.Templateworkflowid, x.Projectid }, "UQ_Permissions_CodeScope").IsUnique().HasFilter(null);   // was a UNIQUE constraint
                t.HasOne<TemplateWorkflow>().WithMany().HasForeignKey(x => x.Templateworkflowid).HasConstraintName("FK_Permissions_TemplateWorkflow").OnDelete(DeleteBehavior.Cascade);
            });

            b.Entity<Position>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_Positions_Id");
                t.Property(x => x.Name).HasMaxLength(200);
                t.Property(x => x.Departmentid).HasColumnName("DepartmentId");
                t.Property(x => x.Managerpositionid).HasColumnName("ManagerPositionId");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_Positions_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_Positions_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Departmentid, "IX_Positions_DepartmentId");
                t.HasIndex(x => x.Name, "UQ_Positions_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
            });

            b.Entity<ProjectBoardColumnStatus>(t =>
            {
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjBoardColumnStatuses_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
            });

            b.Entity<ProjectBoardColumn>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjBoardColumns_WipLimit", e.Sql("[WipLimit] IS NULL OR ([WipLimit] > 0 AND [WipLimit] <= 999)"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjBoardColumns_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Sortorder).HasDefault("0", "DF_ProjBoardColumns_SortOrder");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjBoardColumns_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Id, x.Projectid }, "UQ_ProjBoardColumns_IdProject").IsUnique().HasFilter(null);   // was a UNIQUE constraint
                t.HasIndex(x => new { x.Projectid, x.Name }, "UQ_ProjBoardColumns_Name").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<ProjectFormerCode>(t =>
            {
                t.Property(x => x.Code).HasMaxLength(10);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjFormerCodes_CreatedAt");
                t.HasIndex(x => x.Projectid, "IX_ProjFormerCodes_Project");
            });

            b.Entity<TicketResolution>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TicketResolutions_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Description).HasMaxLength(500);
                t.Property(x => x.Sortorder).HasDefault("0", "DF_TicketResolutions_SortOrder");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_TicketResolutions_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TicketResolutions_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Name, "UQ_TicketResolutions_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
            });

            b.Entity<ProjectVersion>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjVersions_Dates", e.Sql("[ReleaseDate] >= [StartDate]"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjVersions_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Description).HasMaxLength(2000);
                t.Property(x => x.Startdate).HasPrecision(0);
                t.Property(x => x.Releasedate).HasPrecision(0);
                t.Property(x => x.Isreleased).HasDefault(e.Sql("{false}"), "DF_ProjVersions_IsReleased");
                t.Property(x => x.Isarchived).HasDefault(e.Sql("{false}"), "DF_ProjVersions_IsArchived");
                t.Property(x => x.Sortorder).HasDefault("0", "DF_ProjVersions_SortOrder");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_ProjVersions_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjVersions_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Projectid, x.Name }, "UQ_ProjVersions_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
            });

            b.Entity<ProjectTicketVersion>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjTicketVersions_Kind", e.Sql("[Kind] IN ('Fix', 'Affects')"));
                });
                t.Property(x => x.Kind).HasMaxLength(10);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTicketVersions_CreatedAt");
                t.HasIndex(x => x.Projectversionid, "IX_ProjTicketVersions_Version");
            });

            b.Entity<ProjectComponent>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjComponents_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Description).HasMaxLength(1000);
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_ProjComponents_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjComponents_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Projectid, x.Name }, "UQ_ProjComponents_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
            });

            b.Entity<ProjectTicketComponent>(t =>
            {
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTicketComponents_CreatedAt");
                t.HasIndex(x => x.Projectcomponentid, "IX_ProjTicketComponents_Component");
            });

            b.Entity<ProjectTicketVote>(t =>
            {
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTicketVotes_CreatedAt");
                t.HasIndex(x => x.Userid, "IX_ProjTicketVotes_User");
            });

            b.Entity<ProjectTicketWebLink>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjTicketWebLinks_Url", e.Sql("[Url] LIKE 'http://%' OR [Url] LIKE 'https://%'"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjTicketWebLinks_Id");
                t.Property(x => x.Url).HasMaxLength(2000);
                t.Property(x => x.Title).HasMaxLength(255);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTicketWebLinks_CreatedAt");
                t.HasIndex(x => x.Projectticketid, "IX_ProjTicketWebLinks_Ticket");
            });

            b.Entity<ProjectTicketCommentReaction>(t =>
            {
                t.Property(x => x.Emoji).HasMaxLength(32).UseCollation(e.CaseSensitiveCollation);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTicketCommentReactions_CreatedAt");
            });

            b.Entity<ProjectFilter>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjFilters_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Query).HasMaxLength(2000);
                t.Property(x => x.Isshared).HasDefault(e.Sql("{false}"), "DF_ProjFilters_IsShared");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjFilters_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Projectid, x.Userid, x.Name }, "UQ_ProjFilters_Name").IsUnique().HasFilter(null);
            });

            b.Entity<ProjectTicketFormerKey>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjTicketFormerKeys_Number", e.Sql("[Number] > 0"));
                });
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTicketFormerKeys_CreatedAt");
                t.HasIndex(x => x.Projectticketid, "IX_ProjTicketFormerKeys_Ticket");
            });

            b.Entity<ProjectLabel>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjLabels_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_ProjLabels_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjLabels_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Projectid, x.Name }, "UQ_ProjLabels_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
                t.HasOne<Project>().WithMany().HasForeignKey(x => x.Projectid).HasConstraintName("FK_ProjLabels_Project").OnDelete(DeleteBehavior.ClientNoAction);
            });

            b.Entity<ProjectSprint>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjSprints_CompletedAfterStart", e.Sql("[CompletedAt] >= [StartedAt]"));
                    x.HasCheckConstraint("CK_ProjSprints_CompletedStarted", e.Sql("[CompletedAt] IS NULL OR [StartedAt] IS NOT NULL"));
                    x.HasCheckConstraint("CK_ProjSprints_StartedHasEnd", e.Sql("[StartedAt] IS NULL OR [EndDate] IS NOT NULL"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjSprints_Id");
                t.Property(x => x.Name).HasMaxLength(200);
                t.Property(x => x.Goal).HasMaxLength(500);
                t.Property(x => x.Enddate).HasPrecision(0);
                t.Property(x => x.Startedat).HasPrecision(0);
                t.Property(x => x.Completedat).HasPrecision(0);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjSprints_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Projectid, "IX_ProjSprints_Project");
                t.HasIndex(x => x.Projectid, "UQ_ProjSprints_Active").IsUnique().HasFilter(e.Sql("[StartedAt] IS NOT NULL AND [CompletedAt] IS NULL"));
                t.HasIndex(x => new { x.Id, x.Projectid }, "UQ_ProjSprints_IdProject").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<ProjectTicketChangeItem>(t =>
            {
                t.Property(x => x.Field).HasMaxLength(50);
            });

            b.Entity<ProjectTicketChange>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjTicketChanges_Number", e.Sql("[Number] > 0"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjTicketChanges_Id");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTicketChanges_CreatedAt");
                t.HasIndex(x => new { x.Projectticketid, x.Number }, "UQ_ProjTicketChanges_Number").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<ProjectTicketComment>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjTicketComments_Id");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_ProjTicketComments_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTicketComments_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Projectticketid, "IX_ProjTicketComments_Ticket");
            });

            b.Entity<ProjectTicketFieldValue>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjTicketFieldValues_OneValue", e.Sql("CASE WHEN [TextValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [NumberValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [DateValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [BoolValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [TicketFieldOptionId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [UserId] IS NULL THEN 0 ELSE 1 END = 1"));
                });
                t.Property(x => x.Numbervalue).HasPrecision(19, 4);
                t.Property(x => x.Datevalue).HasPrecision(0);
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasOne<TicketField>().WithMany().HasForeignKey(x => x.Ticketfieldid).HasConstraintName("FK_ProjTicketFieldValues_Field").OnDelete(DeleteBehavior.ClientNoAction);
                t.HasOne<User>().WithMany().HasForeignKey(x => x.Userid).HasConstraintName("FK_ProjTicketFieldValues_User").OnDelete(DeleteBehavior.ClientNoAction);
            });

            b.Entity<ProjectTicketFile>(t =>
            {
                t.HasIndex(x => x.Projectticketid, "IX_ProjTicketFiles_Ticket");
            });

            b.Entity<ProjectTicketLabel>(t =>
            {
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTicketLabels_CreatedAt");
                t.HasIndex(x => x.Projectlabelid, "IX_ProjTicketLabels_Label");
            });

            b.Entity<ProjectTicketLink>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjTicketLinks_NotSelf", e.Sql("[SourceTicketId] <> [TargetTicketId]"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjTicketLinks_Id");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTicketLinks_CreatedAt");
                t.HasIndex(x => x.Targetticketid, "IX_ProjTicketLinks_Target");
                t.HasIndex(x => new { x.Sourceticketid, x.Targetticketid, x.Ticketlinktypeid }, "UQ_ProjTicketLinks_Link").IsUnique().HasFilter(null);   // was a UNIQUE constraint
                t.HasOne<Actor>().WithMany().HasForeignKey(x => x.Actorid).HasConstraintName("FK_ProjTicketLinks_Actor").OnDelete(DeleteBehavior.ClientNoAction);
            });

            b.Entity<ProjectTicketMention>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjTicketMentions_Place", e.Sql("[ProjectTicketCommentId] IS NULL OR [ProjectTicketChangeId] IS NULL"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjTicketMentions_Id");
                t.HasIndex(x => x.Userid, "IX_ProjTicketMentions_User");
            });

            b.Entity<TicketSetupField>(t =>
            {
                t.Property(x => x.Isrequired).HasDefault(e.Sql("{false}"), "DF_TicketSetupFields_IsRequired");
                t.Property(x => x.Sortorder).HasDefault("0", "DF_TicketSetupFields_SortOrder");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TicketSetupFields_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasOne<TicketField>().WithMany().HasForeignKey(x => x.Ticketfieldid).HasConstraintName("FK_TicketSetupFields_Field").OnDelete(DeleteBehavior.ClientNoAction);
            });

            b.Entity<TicketSetupType>(t =>
            {
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TicketSetupTypes_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Ticketworkflowid, "IX_TicketSetupTypes_Workflow");
            });

            b.Entity<TicketSetup>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TicketSetups_Id");
                t.Property(x => x.Name).HasMaxLength(200);
                t.Property(x => x.Description).HasMaxLength(1000);
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_TicketSetups_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TicketSetups_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                // Names unique per owner (the company's among themselves, a project's own); one own setup per project.
                t.HasIndex(x => new { x.Projectid, x.Name }, "UQ_TicketSetups_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
                t.HasIndex(x => x.Projectid, "UQ_TicketSetups_OwnProject").IsUnique().HasFilter(e.Sql("[ProjectId] IS NOT NULL"));
            });

            b.Entity<ProjectTicketWorklog>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjTicketWorklogs_Minutes", e.Sql("[Minutes] > 0"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjTicketWorklogs_Id");
                t.Property(x => x.Startedat).HasPrecision(0);
                t.Property(x => x.Note).HasMaxLength(1000);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTicketWorklogs_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Projectticketid, "IX_ProjTicketWorklogs_Ticket");
            });

            b.Entity<ProjectTicket>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjTickets_NotOwnParent", e.Sql("[ParentTicketId] <> [Id]"));
                    x.HasCheckConstraint("CK_ProjTickets_Number", e.Sql("[Number] > 0"));
                    x.HasCheckConstraint("CK_ProjTickets_Remaining", e.Sql("[RemainingMinutes] >= 0"));
                });
                t.Property(x => x.Startdate).HasPrecision(0);
                t.Property(x => x.Isflagged).HasDefault(e.Sql("{false}"), "DF_ProjTickets_IsFlagged");
                t.HasIndex(x => x.Ticketresolutionid, "IX_ProjTickets_Resolution");
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjTickets_Id");
                t.Property(x => x.Title).HasMaxLength(255);
                t.Property(x => x.Duedate).HasPrecision(0);
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_ProjTickets_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTickets_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.Property(x => x.Storypoints).HasPrecision(5, 1);
                t.HasIndex(x => x.Owneruserid, "IX_ProjTickets_Owner");
                t.HasIndex(x => x.Parentticketid, "IX_ProjTickets_Parent");
                t.HasIndex(x => x.Projectsprintid, "IX_ProjTickets_Sprint");
                t.HasIndex(x => new { x.Projectid, x.Number }, "UQ_ProjTickets_Number").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<Project>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_Projects_Code", e.Sql("[Code] NOT LIKE '%-%'"));
                    x.HasCheckConstraint("CK_Projects_Tone", e.Sql("[Tone] IS NULL OR [Tone] IN ('blue', 'amber', 'violet', 'green', 'magenta', 'teal', 'indigo', 'sky')"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_Projects_Id");
                t.Property(x => x.Code).HasMaxLength(10);
                t.Property(x => x.Name).HasMaxLength(200);
                t.Property(x => x.Description).HasMaxLength(2000);
                t.Property(x => x.Tone).HasMaxLength(12);
                t.Property(x => x.Isarchived).HasDefault(e.Sql("{false}"), "DF_Projects_IsArchived");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_Projects_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_Projects_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Name, "UQ_Projects_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
                t.HasIndex(x => x.Code, "UQ_Projects_Code").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<ProjectFeature>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjFeatures_Feature", e.Sql("[Feature] IN ('Backlog', 'Sprints', 'Estimation')"));
                });
                t.Property(x => x.Feature).HasMaxLength(20);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjFeatures_CreatedAt");
            });

            b.Entity<ProjectCategory>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjCategories_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Description).HasMaxLength(500);
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_ProjCategories_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjCategories_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Name, "UQ_ProjCategories_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
            });

            b.Entity<ProjectTemplate>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjTemplates_Family", e.Sql("[Family] IN ('Software', 'Business')"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_ProjTemplates_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Description).HasMaxLength(500);
                t.Property(x => x.Family).HasMaxLength(10);
                t.Property(x => x.Sortorder).HasDefault("0", "DF_ProjTemplates_SortOrder");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_ProjTemplates_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTemplates_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Name, "UQ_ProjTemplates_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
            });

            b.Entity<ProjectTemplateType>(t =>
            {
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTemplateTypes_CreatedAt");
            });

            b.Entity<ProjectTemplateFeature>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_ProjTemplateFeatures_Feature", e.Sql("[Feature] IN ('Backlog', 'Sprints', 'Estimation')"));
                });
                t.Property(x => x.Feature).HasMaxLength(20);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_ProjTemplateFeatures_CreatedAt");
            });

            b.Entity<SignInEvent>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_SignInEvents_Kind", e.Sql("[Kind] IN ('SignedIn', 'SignedOut', 'Failed', 'LockedOut', 'Stopped', 'Unlocked', 'PasswordSet', 'PasswordChanged', 'PasswordReset', 'TwoFactorChanged', 'TwoFactorFailed', 'SignedOutEverywhere')"));
                    x.HasCheckConstraint("CK_SignInEvents_Reason", e.Sql("([Kind] = 'Failed' AND [Reason] IN ('WrongPassword', 'UnknownEmail', 'NoPassword', 'Removed', 'TooMany')) OR ([Kind] <> 'Failed' AND [Reason] IS NULL)"));
                    x.HasCheckConstraint("CK_SignInEvents_Who", e.Sql("([UserId] IS NULL AND [Email] IS NOT NULL) OR ([UserId] IS NOT NULL AND [Email] IS NULL)"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_SignInEvents_Id");
                t.Property(x => x.Email).HasMaxLength(256);
                t.Property(x => x.Kind).HasMaxLength(30);
                t.Property(x => x.Reason).HasMaxLength(30);
                t.Property(x => x.Ipaddress).HasMaxLength(45);
                t.Property(x => x.Useragent).HasMaxLength(400);
                // Milliseconds: the lockout rule orders the events by it, and two can come in the same second (an unlock
                // right after the lockout; Lockout, SignInStore.SinceLastClearAsync).
                t.Property(x => x.Createdat).HasPrecision(3).HasDefault(e.UtcNow, "DF_SignInEvents_CreatedAt");
                t.HasIndex(x => x.Createdat, "IX_SignInEvents_CreatedAt");
                t.HasIndex(x => new { x.Userid, x.Createdat }, "IX_SignInEvents_User");
            });

            b.Entity<TemplateWorkflowField>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_TplWfFields_DataType", e.Sql("[DataType] IN ('Text', 'Number', 'Decimal', 'Date', 'DateTime', 'Bool', 'Table', 'Reference', 'Files')"));
                    x.HasCheckConstraint("CK_TplWfFields_TableTopLevel", e.Sql("NOT ([DataType] = 'Table' AND [ParentFieldId] IS NOT NULL)"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TplWfFields_Id");
                t.Property(x => x.Code).HasMaxLength(TemplateWorkflowField.CodeMaxLength);
                t.Property(x => x.Label).HasMaxLength(TemplateWorkflowField.LabelMaxLength);
                t.Property(x => x.Datatype).HasMaxLength(20);
                t.Property(x => x.Sortorder).HasDefault("0", "DF_TplWfFields_SortOrder");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_TplWfFields_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TplWfFields_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Templateworkflowid, x.Parentfieldid, x.Code }, "UQ_TplWfFields_ActiveCode").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
                t.HasOne<TemplateWorkflowField>().WithMany().HasForeignKey(x => x.Parentfieldid).HasConstraintName("FK_TplWfFields_Parent").OnDelete(DeleteBehavior.ClientNoAction);
            });

            b.Entity<TemplateWorkflowGroup>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TplWfGroups_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Sortorder).HasDefault("0", "DF_TplWfGroups_SortOrder");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TplWfGroups_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Name, "UQ_TplWfGroups_Name").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<TemplateWorkflowRelation>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TplWfRelations_Id");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TplWfRelations_CreatedAt");
                t.HasIndex(x => x.Childtemplateworkflowid, "IX_TplWfRelations_ChildWorkflow");
                t.HasIndex(x => x.Startactionid, "IX_TplWfRelations_StartAction");
                t.HasIndex(x => new { x.Parenttemplateworkflowstepid, x.Childtemplateworkflowid }, "UQ_TplWfRelations_Pair").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<TemplateWorkflowSchedule>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_TplWfSchedules_Repeat", e.Sql("[Repeat] IN ('Once', 'Daily', 'Weekly', 'Monthly')"));
                    x.HasCheckConstraint("CK_TplWfSchedules_OnNonWorkingDay", e.Sql("[OnNonWorkingDay] IN ('Run', 'NextWorkday', 'Skip')"));
                });
                t.Property(x => x.Repeat).HasMaxLength(20);
                // A run on a day that is not a working day (2026-11-15): at its time anyway, as every schedule before it.
                t.Property(x => x.Onnonworkingday).HasMaxLength(12).HasDefault(e.Sql("'Run'"), "DF_TplWfSchedules_OnNonWorkingDay");
                t.Property(x => x.Startsat).HasPrecision(0);
                t.Property(x => x.Problem).HasMaxLength(400);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TplWfSchedules_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Templateworkflowstepactionid, "IX_TplWfSchedules_Action");
            });

            b.Entity<TemplateWorkflowStepAction>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_TplWfStepActs_Visible", e.Sql("NOT ([HideOnFirstVisit] = {true} AND [HideOnRevisit] = {true})"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TplWfStepActs_Id");
                t.Property(x => x.Templateworkflowstepid).HasColumnName("TemplateWorkflowStepId");
                t.Property(x => x.Actionname).HasMaxLength(100);
                t.Property(x => x.Sortorder).HasDefault("0", "DF_TplWfStepActs_SortOrder");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TplWfStepActs_CreatedAt");
                t.Property(x => x.Hideonfirstvisit).HasDefault(e.Sql("{false}"), "DF_TplWfStepActs_HideOnFirstVisit");
                t.Property(x => x.Hideonrevisit).HasDefault(e.Sql("{false}"), "DF_TplWfStepActs_HideOnRevisit");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Templateworkflowstepid, x.Actionname }, "UQ_TplWfStepActs_StepAction").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<TemplateWorkflowStepField>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_TplWfStepFields_Mode", e.Sql("[Mode] IN ('ReadOnly', 'Editable', 'Required')"));
                });
                t.Property(x => x.Mode).HasMaxLength(20);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TplWfStepFields_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
            });

            b.Entity<TemplateWorkflowStep>(t =>
            {
                t.ToTable(x =>
                {
                    // Only Start and Task (the Condition type went on 2026-12-01: a path's own condition decides it).
                    x.HasCheckConstraint("CK_TplWfSteps_StepType", e.Sql("[StepType] IN ('Start', 'Task')"));
                    x.HasCheckConstraint("CK_TplWfSteps_Timer", e.Sql("([TimerMinutes] IS NULL AND [TimerActionId] IS NULL) OR ([TimerMinutes] > 0 AND [TimerActionId] IS NOT NULL)"));
                    x.HasCheckConstraint("CK_TplWfSteps_TimerCounts", e.Sql("[TimerCounts] IN ('Clock', 'WorkingTime')"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TplWfSteps_Id");
                t.Property(x => x.Templateworkflowid).HasColumnName("TemplateWorkflowId");
                t.Property(x => x.Name).HasMaxLength(200);
                t.Property(x => x.Steptype).HasMaxLength(20);
                t.Property(x => x.Sortorder).HasDefault("0", "DF_TplWfSteps_SortOrder");
                // What the timer counts (2026-11-15): the clock, as every timer before it, or the business calendar's working time.
                t.Property(x => x.Timercounts).HasMaxLength(12).HasDefault(e.Sql("'Clock'"), "DF_TplWfSteps_TimerCounts");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TplWfSteps_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Templateworkflowid, "IX_TplWfSteps_TemplateId");
            });

            b.Entity<TemplateWorkflowTransition>(t =>
            {
                t.ToTable(x =>
                {
                    // A path an action takes may lead back to its own step (2026-12-01: the step opens again); an automatic
                    // path may not (TemplateWorkflowTransition.LoopsForEver). It was CK_TplWfTransitions_NoSelfLoop, every path.
                    x.HasCheckConstraint("CK_TplWfTransitions_NoAutoLoop", e.Sql("[FromStepId] <> [ToStepId] OR [TemplateWorkflowStepActionId] IS NOT NULL"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TplWfTransitions_Id");
                t.Property(x => x.Fromstepid).HasColumnName("FromStepId");
                t.Property(x => x.Tostepid).HasColumnName("ToStepId");
                t.Property(x => x.Templateworkflowstepactionid).HasColumnName("TemplateWorkflowStepActionId");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TplWfTransitions_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Fromstepid, x.Templateworkflowstepactionid }, "IX_TplWfTransitions_FromStep");
            });

            b.Entity<TemplateWorkflowVersion>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_TplWfVersions_Content", e.Sql("ISJSON([Content]) = 1"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TplWfVersions_Id");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TplWfVersions_CreatedAt");
                t.Property(x => x.Isactive).HasDefault(e.Sql("{false}"), "DF_TplWfVersions_IsActive");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Templateworkflowid, "UQ_TplWfVersions_Active").IsUnique().HasFilter(e.Sql("[IsActive] = {true}"));
                t.HasIndex(x => new { x.Templateworkflowid, x.Number }, "UQ_TplWfVersions_Number").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<TemplateWorkflow>(t =>
            {
                // IsReport and IsBackground together: a report opened only from a row button, not in the menu (2026-11-25).
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_TplWorkflows_Status", e.Sql("[Status] IN ('OnDesign', 'Active', 'Passive')"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TplWorkflows_Id");
                t.Property(x => x.Name).HasMaxLength(200);
                t.Property(x => x.Status).HasMaxLength(20).HasDefault(e.Sql("'OnDesign'"), "DF_TplWorkflows_Status");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_TplWorkflows_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TplWorkflows_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.Property(x => x.Isreport).HasDefault(e.Sql("{false}"), "DF_TplWorkflows_IsReport");
                t.Property(x => x.Isbackground).HasDefault(e.Sql("{false}"), "DF_TplWorkflows_IsBackground");
                t.HasIndex(x => x.Groupid, "IX_TplWorkflows_Group");
                t.HasIndex(x => x.Name, "UQ_TemplateWorkflows_Name").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<TicketFieldOption>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TicketFieldOptions_Id");
                t.Property(x => x.Name).HasMaxLength(200);
                t.Property(x => x.Sortorder).HasDefault("0", "DF_TicketFieldOptions_SortOrder");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_TicketFieldOptions_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TicketFieldOptions_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Ticketfieldid, x.Name }, "UQ_TicketFieldOptions_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
                t.HasIndex(x => new { x.Ticketfieldid, x.Id }, "UQ_TicketFieldOptions_FieldId").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<TicketField>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_TicketFields_DataType", e.Sql("[DataType] IN ('Text', 'Number', 'Date', 'Bool', 'Option', 'User')"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TicketFields_Id");
                t.Property(x => x.Name).HasMaxLength(200);
                t.Property(x => x.Datatype).HasMaxLength(20);
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_TicketFields_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TicketFields_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Projectid, x.Name }, "UQ_TicketFields_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
            });

            b.Entity<TicketLinkType>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TicketLinkTypes_Id");
                t.Property(x => x.Outwardname).HasMaxLength(100);
                t.Property(x => x.Inwardname).HasMaxLength(100);
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_TicketLinkTypes_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TicketLinkTypes_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Outwardname, "UQ_TicketLinkTypes_ActiveOutwardName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
            });

            b.Entity<TicketPriority>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TicketPriorities_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Sortorder).HasDefault("0", "DF_TicketPriorities_SortOrder");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_TicketPriorities_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TicketPriorities_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Name, "UQ_TicketPriorities_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
            });

            b.Entity<TicketStatus>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_TicketStatuses_Category", e.Sql("[Category] IN ('ToDo', 'InProgress', 'Done')"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TicketStatuses_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Category).HasMaxLength(20);
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_TicketStatuses_IsDeleted");
                t.Property(x => x.Ispassive).HasDefault(e.Sql("{false}"), "DF_TicketStatuses_IsPassive");
                t.HasIndex(x => x.Notifyassignmentid, "IX_TicketStatuses_NotifyList");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TicketStatuses_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Projectid, x.Name }, "UQ_TicketStatuses_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
            });

            b.Entity<TicketType>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_TicketTypes_Kind", e.Sql("[Kind] IN ('Epic', 'Standard', 'SubTask')"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TicketTypes_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Kind).HasMaxLength(20);
                t.Property(x => x.Sortorder).HasDefault("0", "DF_TicketTypes_SortOrder");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_TicketTypes_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TicketTypes_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Projectid, x.Name }, "UQ_TicketTypes_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
            });

            b.Entity<TicketWorkflowTransition>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_TicketWfTransitions_NoSelfLoop", e.Sql("[FromStatusId] <> [ToStatusId]"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TicketWfTransitions_Id");
                t.Property(x => x.Name).HasMaxLength(100);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TicketWfTransitions_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Ticketworkflowid, x.Fromstatusid, x.Name }, "UQ_TicketWfTransitions_FromName").IsUnique().HasFilter(null);   // was a UNIQUE constraint
                t.HasIndex(x => new { x.Ticketworkflowid, x.Fromstatusid, x.Tostatusid }, "UQ_TicketWfTransitions_FromTo").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<TicketWorkflowPlace>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TicketWfPlaces_Id");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TicketWfPlaces_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Ticketworkflowid, x.Ticketstatusid }, "UQ_TicketWfPlaces_Status").IsUnique().HasFilter(null);
            });

            b.Entity<TicketWorkflow>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_TicketWorkflows_Id");
                t.Property(x => x.Name).HasMaxLength(200);
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_TicketWorkflows_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_TicketWorkflows_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => new { x.Projectid, x.Name }, "UQ_TicketWorkflows_ActiveName").IsUnique().HasFilter(e.Sql("[IsDeleted] = {false}"));
                t.HasIndex(x => new { x.Id, x.Projectid }, "UQ_TicketWorkflows_IdProject").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<UserDevice>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_UserDevices_Platform", e.Sql("[Platform] IN ('iOS', 'Android')"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_UserDevices_Id");
                t.Property(x => x.Platform).HasMaxLength(20);
                t.Property(x => x.Token).HasMaxLength(400);
                t.Property(x => x.Stamphash).HasMaxLength(64);
                t.Property(x => x.Appversion).HasMaxLength(40);
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_UserDevices_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Userid, "IX_UserDevices_User");
                t.HasIndex(x => x.Token, "UQ_UserDevices_Token").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<User>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_Users_Availability", e.Sql("[Availability] IN ('Busy', 'Away')"));
                });
                t.Property(x => x.Email).HasMaxLength(256);
                t.Property(x => x.Passwordhash).HasMaxLength(500);
                t.Property(x => x.Securitystamp).HasMaxLength(100);
                t.Property(x => x.Authenticatorkey).HasMaxLength(200);
                t.Property(x => x.Recoverycodes).HasMaxLength(2000);
                t.Property(x => x.Availability).HasMaxLength(20);
                t.Property(x => x.Firstname).HasMaxLength(100);
                t.Property(x => x.Lastname).HasMaxLength(100);
                t.Property(x => x.Positionid).HasColumnName("PositionId");
                t.Property(x => x.Isdeleted).HasDefault(e.Sql("{false}"), "DF_Users_IsDeleted");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_Users_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Photofileid, "IX_Users_PhotoFile");
                t.HasIndex(x => x.Positionid, "IX_Users_PositionId");
                t.HasIndex(x => x.Email, "UQ_Users_Email").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<WorkflowInstance>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_WfInstances_FormData", e.Sql("[FormData] IS NULL OR ISJSON([FormData]) = 1"));
                    x.HasCheckConstraint("CK_WfInstances_Status", e.Sql("[Status] IN ('Running', 'Completed', 'Cancelled')"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_WfInstances_Id");
                t.Property(x => x.Templateworkflowid).HasColumnName("TemplateWorkflowId");
                t.Property(x => x.Initiatoruserid).HasColumnName("InitiatorUserId");
                t.Property(x => x.Status).HasMaxLength(20).HasDefault(e.Sql("'Running'"), "DF_WfInstances_Status");
                t.Property(x => x.Startedat).HasPrecision(0).HasDefault(e.UtcNow, "DF_WfInstances_StartedAt");
                t.Property(x => x.Completedat).HasPrecision(0);
                t.Property(x => x.Requestnumber).HasDefault(e.NextValue("RequestNumbers"), "DF_WfInstances_RequestNumber");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Initiatoruserid, "IX_WfInstances_Initiator");
                t.HasIndex(x => x.Parentworkflowstepid, "IX_WfInstances_ParentStep");
                t.HasIndex(x => x.Projectticketid, "IX_WfInstances_ProjectTicket");
                t.HasIndex(x => x.Status, "IX_WfInstances_Status");
                t.HasIndex(x => x.Templateworkflowversionid, "IX_WfInstances_Version");
                t.HasIndex(x => x.Requestnumber, "UQ_WfInstances_RequestNumber").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<WorkflowStepAction>(t =>
            {
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_WfStepActions_Id");
                t.Property(x => x.Templateworkflowstepactionid).HasColumnName("TemplateWorkflowStepActionId");
                t.Property(x => x.Createdat).HasPrecision(0).HasDefault(e.UtcNow, "DF_WfStepActions_CreatedAt");
                t.HasIndex(x => x.Actorid, "IX_WfStepActions_Actor");
                t.HasIndex(x => x.Templateworkflowstepactionid, "IX_WfStepActions_TemplateAction");
            });

            b.Entity<WorkflowStep>(t =>
            {
                t.ToTable(x =>
                {
                    x.HasCheckConstraint("CK_WfSteps_FieldValues", e.Sql("[FieldValues] IS NULL OR ISJSON([FieldValues]) = 1"));
                });
                t.Property(x => x.Id).HasDefault(e.NewId, "DF_WfSteps_Id");
                t.Property(x => x.Workflowinstanceid).HasColumnName("WorkflowInstanceId");
                t.Property(x => x.Templateworkflowstepid).HasColumnName("TemplateWorkflowStepId");
                t.Property(x => x.Workflowstepactionid).HasColumnName("WorkflowStepActionId");
                t.Property(x => x.Timerproblem).HasMaxLength(400);
                // Milliseconds: a process's rows are ordered by it - a return to a step (WorkflowStepTypes.IsRevisit) can come
                // in the same second as the first visit.
                t.Property(x => x.Createdat).HasPrecision(3).HasDefault(e.UtcNow, "DF_WfSteps_CreatedAt");
                t.Property(x => x.Updatedat).HasPrecision(0);
                t.HasIndex(x => x.Workflowstepactionid, "IX_WfSteps_Action");
                t.HasIndex(x => x.Createdat, "IX_WfSteps_CreatedAt");
                t.HasIndex(x => x.Workflowinstanceid, "IX_WfSteps_Instance");
            });

            // The process schema's own two tables (ProcessDataStore writes them with its SQL).
            b.Entity<ProcessDataModel>(t =>
            {
                t.ToTable("DataModels", DataModels.Schema);
                t.HasKey(x => x.ModelId).HasName("PK_DataModels");
                t.Property(x => x.ModelId).ValueGeneratedNever();
                t.Property(x => x.TableName).HasMaxLength(128);
                t.Property(x => x.CreatedAt).HasPrecision(0).HasDefault(e.UtcNow, "DF_DataModels_CreatedAt");
                t.Property(x => x.UpdatedAt).HasPrecision(0).HasDefault(e.UtcNow, "DF_DataModels_UpdatedAt");
                t.HasIndex(x => x.TableName, "UQ_DataModels_TableName").IsUnique().HasFilter(null);   // was a UNIQUE constraint
            });

            b.Entity<ProcessDataMigration>(t =>
            {
                t.ToTable("DataMigrations", DataModels.Schema);
                t.HasKey(x => new { x.TemplateWorkflowId, x.FileName }).HasName("PK_DataMigrations");
                t.Property(x => x.FileName).HasMaxLength(200);
                t.Property(x => x.AppliedAt).HasPrecision(0).HasDefault(e.UtcNow, "DF_DataMigrations_AppliedAt");
            });
        }

        // The model now says what the database has; what EF does at run time stays as it was before:
        // - a delete: EF does on the client what it did (cascades, sets null), and the database refuses (NO ACTION), except
        //   on the three keys the database cascades;
        // - a default is for SQL written by hand (seed rows, scripts): EF goes on writing every value itself, and makes a new
        //   row's id in the application; only the request number is the database's (its sequence).
        private void KeepRuntimeBehaviour(ModelBuilder b)
        {
            foreach (var entity in b.Model.GetEntityTypes())
            {
                foreach (var key in entity.GetDeclaredForeignKeys())
                    if (!CascadingKeys.Contains(key.GetConstraintName()!))
                        key.DeleteBehavior = key.DeleteBehavior switch
                        {
                            DeleteBehavior.Cascade => DeleteBehavior.ClientCascade,
                            DeleteBehavior.SetNull => DeleteBehavior.ClientSetNull,
                            var same => same
                        };
                foreach (var property in entity.GetDeclaredProperties())
                {
                    if (property.GetDefaultValueSql() is null)
                        continue;
                    if (property.IsPrimaryKey() && property.ClrType == typeof(Guid))
                        b.Entity(entity.Name).Property(property.Name).HasValueGenerator(Engine.IdGenerator);
                    else if (!(entity.ClrType == typeof(WorkflowInstance) && property.Name == nameof(WorkflowInstance.Requestnumber)))
                        property.ValueGenerated = ValueGenerated.Never;
                }
            }
        }
    }

    internal static class SchemaBuilding
    {
        /// <summary>A database default under its own name (DF_...; SQL Server keeps it, PostgreSQL's defaults have no name).</summary>
        public static PropertyBuilder<T> HasDefault<T>(this PropertyBuilder<T> property, string sql, string name)
        {
            property.HasDefaultValueSql(sql);
            property.Metadata.SetDefaultConstraintName(name);
            return property;
        }
    }
}
