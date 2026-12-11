using App.Domain.Entities;
using App.Persistence.Engines;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Reflection;

namespace App.Repositories
{
    /// <summary>
    /// The product's tables. The model is also the schema's single source (user decision 2026-11-02): each database's
    /// subclass (Engines/&lt;Name&gt;/&lt;Name&gt;Context) has its migrations generated from it; what the database has beyond
    /// the relationships (lengths, defaults, checks, indexes) is in AppDbContextSchema.cs.
    /// </summary>
    public abstract partial class AppDbContext(DbContextOptions options, DatabaseEngine engine) : DbContext(options)
    {
            /// <summary>The database this context runs on.</summary>
            protected DatabaseEngine Engine { get; } = engine;

            public DbSet<Delegation> Delegations { get; set; }
            public DbSet<Department> Departments { get; set; }
            public DbSet<Permission> Permissions { get; set; }
            public DbSet<Position> Positions { get; set; }
            public DbSet<TemplateWorkflow> TemplateWorkflows { get; set; }
            public DbSet<TemplateWorkflowStepAction> TemplateWorkflowStepActions { get; set; }
            public DbSet<TemplateWorkflowStep> TemplateWorkflowSteps { get; set; }
            public DbSet<TemplateWorkflowTransition> TemplateWorkflowTransitions { get; set; }
            public DbSet<TemplateWorkflowRelation> TemplateWorkflowRelations { get; set; }
            public DbSet<TemplateWorkflowField> TemplateWorkflowFields { get; set; }
            public DbSet<TemplateWorkflowStepField> TemplateWorkflowStepFields { get; set; }
            public DbSet<Assignment> Assignments { get; set; }
            public DbSet<Assignee> Assignees { get; set; }
            public DbSet<Actor> Actors { get; set; }
            public DbSet<AssistantMachine> AssistantMachines { get; set; }
            public DbSet<BusinessCalendar> BusinessCalendars { get; set; }
            public DbSet<BusinessCalendarHour> BusinessCalendarHours { get; set; }
            public DbSet<BusinessCalendarHoliday> BusinessCalendarHolidays { get; set; }
            public DbSet<CompanySetting> CompanySettings { get; set; }
            public DbSet<AuditLog> AuditLogs { get; set; }
            public DbSet<SignInEvent> SignInEvents { get; set; }
            public DbSet<TemplateWorkflowSchedule> TemplateWorkflowSchedules { get; set; }
            public DbSet<TemplateWorkflowGroup> TemplateWorkflowGroups { get; set; }
            public DbSet<UploadedFile> Files { get; set; }
            public DbSet<User> Users { get; set; }
            public DbSet<WorkflowInstance> WorkflowInstances { get; set; }
            public DbSet<WorkflowStepAction> WorkflowStepActions { get; set; }
            public DbSet<WorkflowStep> WorkflowSteps { get; set; }
            public DbSet<TemplateWorkflowVersion> TemplateWorkflowVersions { get; set; }
            // Work tracking: a project's own tables (Project...) and the definitions every project shares (Ticket...).
            public DbSet<Project> Projects { get; set; }
            public DbSet<ProjectFeature> ProjectFeatures { get; set; }
            public DbSet<ProjectCategory> ProjectCategories { get; set; }
            public DbSet<ProjectTemplate> ProjectTemplates { get; set; }
            public DbSet<ProjectTemplateType> ProjectTemplateTypes { get; set; }
            public DbSet<ProjectTemplateFeature> ProjectTemplateFeatures { get; set; }
            public DbSet<ProjectFormerCode> ProjectFormerCodes { get; set; }
            public DbSet<ProjectLabel> ProjectLabels { get; set; }
            public DbSet<ProjectTicketLabel> ProjectTicketLabels { get; set; }
            public DbSet<ProjectTicketLink> ProjectTicketLinks { get; set; }
            public DbSet<ProjectTicketWorklog> ProjectTicketWorklogs { get; set; }
            public DbSet<ProjectVersion> ProjectVersions { get; set; }
            public DbSet<ProjectTicketVersion> ProjectTicketVersions { get; set; }
            public DbSet<ProjectComponent> ProjectComponents { get; set; }
            public DbSet<ProjectTicketComponent> ProjectTicketComponents { get; set; }
            public DbSet<ProjectTicketVote> ProjectTicketVotes { get; set; }
            public DbSet<ProjectTicketWebLink> ProjectTicketWebLinks { get; set; }
            public DbSet<ProjectTicketCommentReaction> ProjectTicketCommentReactions { get; set; }
            public DbSet<TicketResolution> TicketResolutions { get; set; }
            public DbSet<ProjectTicketFormerKey> ProjectTicketFormerKeys { get; set; }
            public DbSet<ProjectFilter> ProjectFilters { get; set; }
            public DbSet<TicketSetup> TicketSetups { get; set; }
            public DbSet<TicketSetupType> TicketSetupTypes { get; set; }
            public DbSet<TicketSetupField> TicketSetupFields { get; set; }
            public DbSet<ProjectTicketFieldValue> ProjectTicketFieldValues { get; set; }
            public DbSet<TicketLinkType> TicketLinkTypes { get; set; }
            public DbSet<TicketField> TicketFields { get; set; }
            public DbSet<TicketFieldOption> TicketFieldOptions { get; set; }
            public DbSet<ProjectTicket> ProjectTickets { get; set; }
            public DbSet<ProjectTicketComment> ProjectTicketComments { get; set; }
            public DbSet<ProjectTicketFile> ProjectTicketFiles { get; set; }
            public DbSet<ProjectTicketChange> ProjectTicketChanges { get; set; }
            public DbSet<ProjectTicketChangeItem> ProjectTicketChangeItems { get; set; }
            public DbSet<ProjectTicketMention> ProjectTicketMentions { get; set; }
            public DbSet<NotificationRead> NotificationReads { get; set; }
            public DbSet<UserDevice> UserDevices { get; set; }
            public DbSet<ProjectBoardColumn> ProjectBoardColumns { get; set; }
            public DbSet<ProjectBoardColumnStatus> ProjectBoardColumnStatuses { get; set; }
            public DbSet<ProjectSprint> ProjectSprints { get; set; }
            public DbSet<TicketType> TicketTypes { get; set; }
            public DbSet<TicketPriority> TicketPriorities { get; set; }
            public DbSet<TicketStatus> TicketStatuses { get; set; }
            public DbSet<TicketWorkflow> TicketWorkflows { get; set; }
            public DbSet<TicketWorkflowTransition> TicketWorkflowTransitions { get; set; }
            public DbSet<TicketWorkflowPlace> TicketWorkflowPlaces { get; set; }
            // The development the code host tells of, and the tickets it names.
            public DbSet<CodeItem> CodeItems { get; set; }
            public DbSet<ProjectTicketCodeItem> ProjectTicketCodeItems { get; set; }
            // Chat: channels, a person's own state in one, messages and the text an edit replaced.
            public DbSet<Channel> Channels { get; set; }
            public DbSet<ChannelMember> ChannelMembers { get; set; }
            public DbSet<ChannelMessage> ChannelMessages { get; set; }
            public DbSet<ChannelMessageVersion> ChannelMessageVersions { get; set; }
            public DbSet<ChannelMessageReaction> ChannelMessageReactions { get; set; }
            public DbSet<ChannelMessageFile> ChannelMessageFiles { get; set; }
            public DbSet<ChannelMessageMention> ChannelMessageMentions { get; set; }
            public DbSet<Meeting> Meetings { get; set; }
            public DbSet<MeetingParticipant> MeetingParticipants { get; set; }
        // Every time is UTC: written as it is (with no kind, which a column without a time zone takes on every database) and
        // read back marked as UTC.
        private static readonly ValueConverter<DateTime, DateTime> ReadAsUtc =
            new(value => DateTime.SpecifyKind(value, DateTimeKind.Unspecified), value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

        // The database's indexes are listed one by one (AppDbContextSchema.cs): EF adds none of its own for foreign keys.
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
            configurationBuilder.Conventions.Remove(typeof(ForeignKeyIndexConvention));

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Delegation>(entity =>
            {
                entity.Property(e => e.Id).HasColumnName("Id");
                entity.Property(e => e.Startdate).HasColumnName("StartDate");
                entity.Property(e => e.Enddate).HasColumnName("EndDate");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.HasOne(d => d.FromUser).WithMany(p => p.DelegationFromUsers)
                      .HasForeignKey(d => d.Fromuserid)
                      .HasConstraintName("FK_Delegations_FromUser");
                entity.Property(e => e.Assignmentid).HasColumnName("AssignmentId");
                entity.HasOne(d => d.Assignment).WithMany()
                      .HasForeignKey(d => d.Assignmentid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_Delegations_Assignment");

            });

            modelBuilder.Entity<Department>(entity =>
            {
                entity.Property(e => e.Name).HasColumnName("Name");
                entity.Property(e => e.Isroot).HasColumnName("IsRoot");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.Property(e => e.Updatedat).HasColumnName("UpdatedAt");
                entity.HasOne(d => d.User).WithMany(p => p.Departments)
                      .HasForeignKey(d => d.Manageruserid)
                      .HasConstraintName("FK_Departments_ManagerUser");
                entity.HasOne(d => d.ParentDepartmentIdNavigation).WithMany(p => p.InverseParentDepartmentNavigation)
                      .HasForeignKey(d => d.Parentdepartmentid)
                      .HasConstraintName("FK_Departments_Parent");

            });

            modelBuilder.Entity<Permission>(entity =>
            {
                entity.Property(e => e.Code).HasColumnName("Code");
                entity.Property(e => e.Templateworkflowid).HasColumnName("TemplateWorkflowId");
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                // A project's own rule is saved after its project and goes with it (the database's key cascades too).
                entity.HasOne<Project>().WithMany()
                      .HasForeignKey(d => d.Projectid)
                      .OnDelete(DeleteBehavior.Cascade)
                      .HasConstraintName("FK_Permissions_Project");
                entity.Property(e => e.Assignmentid).HasColumnName("AssignmentId");
                entity.HasOne(d => d.Assignment).WithMany()
                      .HasForeignKey(d => d.Assignmentid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_Permissions_Assignment");

            });

            modelBuilder.Entity<Position>(entity =>
            {
                entity.Property(e => e.Name).HasColumnName("Name");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.Property(e => e.Updatedat).HasColumnName("UpdatedAt");
                entity.HasOne(d => d.Department).WithMany(p => p.Positions)
                      .HasForeignKey(d => d.Departmentid)
                      .HasConstraintName("FK_Positions_Department");
                entity.HasOne(d => d.ManagerPositionIdNavigation).WithMany(p => p.InverseManagerPositionNavigation)
                      .HasForeignKey(d => d.Managerpositionid)
                      .HasConstraintName("FK_Positions_ManagerPosition");

            });

            modelBuilder.Entity<TemplateWorkflow>(entity =>
            {
                entity.Property(e => e.Name).HasColumnName("Name");
                entity.Property(e => e.Status).HasColumnName("Status").HasConversion<string>();
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.Property(e => e.Updatedat).HasColumnName("UpdatedAt");
                entity.Property(e => e.Groupid).HasColumnName("GroupId");
                entity.Property(e => e.Isreport).HasColumnName("IsReport");
                entity.Property(e => e.Isbackground).HasColumnName("IsBackground");
                entity.HasOne(d => d.Group).WithMany(g => g.TemplateWorkflows)
                      .HasForeignKey(d => d.Groupid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TplWorkflows_Group");
            });

            modelBuilder.Entity<UploadedFile>(entity =>
            {
                entity.ToTable("Files");
                entity.Property(e => e.Contenttype).HasColumnName("ContentType");
                entity.Property(e => e.Filename).HasColumnName("FileName");
                entity.Property(e => e.Actorid).HasColumnName("ActorId");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
            });

            modelBuilder.Entity<TemplateWorkflowGroup>(entity =>
            {
                entity.Property(e => e.Name).HasColumnName("Name");
                entity.Property(e => e.Sortorder).HasColumnName("SortOrder");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
            });

            modelBuilder.Entity<TemplateWorkflowStepAction>(entity =>
            {
                entity.Property(e => e.Actionname).HasColumnName("ActionName");
                entity.Property(e => e.Hideonfirstvisit).HasColumnName("HideOnFirstVisit");
                entity.Property(e => e.Hideonrevisit).HasColumnName("HideOnRevisit");
                entity.Property(e => e.Sortorder).HasColumnName("SortOrder");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.HasOne(d => d.TemplateWorkflowStep).WithMany(p => p.TemplateWorkflowStepActions)
                      .HasForeignKey(d => d.Templateworkflowstepid)
                      .HasConstraintName("FK_TplWfStepActs_Step");

            });

            modelBuilder.Entity<TemplateWorkflowStep>(entity =>
            {
                entity.Property(e => e.Name).HasColumnName("Name");
                entity.Property(e => e.Steptype).HasColumnName("StepType");
                entity.Property(e => e.Sortorder).HasColumnName("SortOrder");
                entity.Property(e => e.Timerminutes).HasColumnName("TimerMinutes");
                entity.Property(e => e.Timeractionid).HasColumnName("TimerActionId");
                entity.Property(e => e.Timercounts).HasColumnName("TimerCounts").HasConversion<string>();
                entity.Property(e => e.Assignmentid).HasColumnName("AssignmentId");
                entity.Property(e => e.Watchassignmentid).HasColumnName("WatchAssignmentId");
                // Who does it and who watches it: each an assignment of its own (cleared before the assignment goes).
                entity.HasOne(d => d.Assignment).WithMany()
                      .HasForeignKey(d => d.Assignmentid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TplWfSteps_Assignment");
                entity.HasOne(d => d.WatchAssignment).WithMany()
                      .HasForeignKey(d => d.Watchassignmentid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TplWfSteps_WatchAssignment");
                // The timer's action is one of the step's own actions (a cycle: the FK is cleared before an action goes).
                entity.HasOne<TemplateWorkflowStepAction>().WithMany()
                      .HasForeignKey(d => d.Timeractionid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TplWfSteps_TimerAction");
                // The action it takes once its sub-processes have all finished: one of its own (cleared before the action goes).
                entity.Property(e => e.Subprocessesdoneactionid).HasColumnName("SubProcessesDoneActionId");
                entity.HasOne<TemplateWorkflowStepAction>().WithMany()
                      .HasForeignKey(d => d.Subprocessesdoneactionid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TplWfSteps_DoneAction");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.HasOne(d => d.TemplateWorkflow).WithMany(p => p.TemplateWorkflowSteps)
                      .HasForeignKey(d => d.Templateworkflowid)
                      .HasConstraintName("FK_TplWfSteps_Template");

            });

            modelBuilder.Entity<TemplateWorkflowTransition>(entity =>
            {
                entity.Property(e => e.Id).HasColumnName("Id");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.HasOne(d => d.TemplateWorkflowStepAction).WithMany(p => p.TemplateWorkflowTransitions)
                      .HasForeignKey(d => d.Templateworkflowstepactionid)
                      .HasConstraintName("FK_TplWfTransitions_Action");
                entity.HasOne(d => d.FromStep).WithMany(p => p.TemplateWorkflowTransitionFromSteps)
                      .HasForeignKey(d => d.Fromstepid)
                      .HasConstraintName("FK_TplWfTransitions_FromStep");
                entity.HasOne(d => d.ToStep).WithMany(p => p.TemplateWorkflowTransitionToSteps)
                      .HasForeignKey(d => d.Tostepid)
                      .HasConstraintName("FK_TplWfTransitions_ToStep");

            });

            modelBuilder.Entity<TemplateWorkflowRelation>(entity =>
            {
                entity.Property(e => e.Parenttemplateworkflowstepid).HasColumnName("ParentTemplateWorkflowStepId");
                entity.Property(e => e.Childtemplateworkflowid).HasColumnName("ChildTemplateWorkflowId");
                // The started process's start action (2026-11-15): an action of its start step; one in use is not deleted.
                entity.Property(e => e.Startactionid).HasColumnName("StartActionId");
                entity.HasOne<TemplateWorkflowStepAction>().WithMany()
                      .HasForeignKey(d => d.Startactionid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TplWfRelations_StartAction");
                entity.HasOne(d => d.ParentStep).WithMany(p => p.TemplateWorkflowRelations)
                      .HasForeignKey(d => d.Parenttemplateworkflowstepid)
                      .HasConstraintName("FK_TplWfRelations_ParentStep");
                entity.HasOne(d => d.ChildWorkflow).WithMany()
                      .HasForeignKey(d => d.Childtemplateworkflowid)
                      .HasConstraintName("FK_TplWfRelations_ChildWorkflow");
            });

            modelBuilder.Entity<TemplateWorkflowField>(entity =>
            {
                entity.Property(e => e.Parentfieldid).HasColumnName("ParentFieldId");
                entity.Property(e => e.Templateworkflowid).HasColumnName("TemplateWorkflowId");
                entity.Property(e => e.Code).HasColumnName("Code");
                entity.Property(e => e.Label).HasColumnName("Label");
                entity.Property(e => e.Datatype).HasColumnName("DataType");
                entity.Property(e => e.Sortorder).HasColumnName("SortOrder");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.HasOne(d => d.TemplateWorkflow).WithMany(p => p.TemplateWorkflowFields)
                      .HasForeignKey(d => d.Templateworkflowid)
                      .HasConstraintName("FK_TplWfFields_Template");
            });

            modelBuilder.Entity<Assignment>(entity =>
            {
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
            });

            modelBuilder.Entity<Assignee>(entity =>
            {
                entity.Property(e => e.Assignmentid).HasColumnName("AssignmentId");
                entity.Property(e => e.Assigneetype).HasColumnName("AssigneeType");
                entity.Property(e => e.Userid).HasColumnName("UserId");
                entity.Property(e => e.Positionid).HasColumnName("PositionId");
                entity.Property(e => e.Departmentid).HasColumnName("DepartmentId");
                entity.Property(e => e.Isexcluded).HasColumnName("IsExcluded");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.HasOne(d => d.Assignment).WithMany(p => p.Assignees)
                      .HasForeignKey(d => d.Assignmentid)
                      .OnDelete(DeleteBehavior.Cascade)
                      .HasConstraintName("FK_Assignees_Assignment");
            });

            modelBuilder.Entity<TemplateWorkflowStepField>(entity =>
            {
                entity.Property(e => e.Templateworkflowstepid).HasColumnName("TemplateWorkflowStepId");
                entity.Property(e => e.Templateworkflowfieldid).HasColumnName("TemplateWorkflowFieldId");
                entity.Property(e => e.Mode).HasColumnName("Mode");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.HasOne(d => d.TemplateWorkflowStep).WithMany(p => p.TemplateWorkflowStepFields)
                      .HasForeignKey(d => d.Templateworkflowstepid)
                      .HasConstraintName("FK_TplWfStepFields_Step");
                entity.HasOne(d => d.TemplateWorkflowField).WithMany(p => p.TemplateWorkflowStepFields)
                      .HasForeignKey(d => d.Templateworkflowfieldid)
                      .HasConstraintName("FK_TplWfStepFields_Field");
            });

            modelBuilder.Entity<TemplateWorkflowSchedule>(entity =>
            {
                entity.Property(e => e.Templateworkflowstepactionid).HasColumnName("TemplateWorkflowStepActionId");
                entity.Property(e => e.Onbehalfofuserid).HasColumnName("OnBehalfOfUserId");
                entity.Property(e => e.Repeat).HasColumnName("Repeat").HasConversion<string>();
                entity.Property(e => e.Startsat).HasColumnName("StartsAt");
                entity.Property(e => e.Onnonworkingday).HasColumnName("OnNonWorkingDay").HasConversion<string>();
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                // The schedule and its actor share the Id.
                entity.HasOne(d => d.Actor).WithOne()
                      .HasForeignKey<TemplateWorkflowSchedule>(d => d.Id)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TplWfSchedules_Actor");
                entity.HasOne(d => d.TemplateWorkflowStepAction).WithMany()
                      .HasForeignKey(d => d.Templateworkflowstepactionid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TplWfSchedules_Action");
                entity.HasOne(d => d.OnBehalfOf).WithMany()
                      .HasForeignKey(d => d.Onbehalfofuserid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TplWfSchedules_User");
            });

            modelBuilder.Entity<AuditLog>(entity =>
            {
                entity.Property(e => e.Actorid).HasColumnName("ActorId");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.Property(e => e.Tablename).HasColumnName("TableName");
                entity.Property(e => e.Rowid).HasColumnName("RowId");
                entity.Property(e => e.Operation).HasColumnName("Operation").HasConversion<string>();
                // A trigger refuses updates: EF must not batch them through OUTPUT.
                entity.ToTable(t => t.HasTrigger("TR_AuditLogs_NoUpdate"));
            });

            modelBuilder.Entity<SignInEvent>(entity =>
            {
                entity.Property(e => e.Userid).HasColumnName("UserId");
                entity.Property(e => e.Kind).HasColumnName("Kind").HasConversion<string>();
                entity.Property(e => e.Reason).HasColumnName("Reason").HasConversion<string>();
                entity.Property(e => e.Ipaddress).HasColumnName("IpAddress");
                entity.Property(e => e.Useragent).HasColumnName("UserAgent");
                entity.HasOne(d => d.User).WithMany()
                      .HasForeignKey(d => d.Userid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_SignInEvents_User");
                // A trigger refuses updates: EF must not batch them through OUTPUT.
                entity.ToTable(t => t.HasTrigger("TR_SignInEvents_NoUpdate"));
            });

            modelBuilder.Entity<UserDevice>(entity =>
            {
                entity.Property(e => e.Userid).HasColumnName("UserId");
                entity.Property(e => e.Platform).HasColumnName("Platform").HasConversion<string>();
                entity.Property(e => e.Stamphash).HasColumnName("StampHash");
                entity.Property(e => e.Appversion).HasColumnName("AppVersion");
                entity.HasOne(d => d.User).WithMany()
                      .HasForeignKey(d => d.Userid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_UserDevices_User");
            });

            modelBuilder.Entity<AssistantMachine>(entity =>
            {
                entity.Property(e => e.Keyhash).HasColumnName("KeyHash");
                entity.Property(e => e.Ison).HasColumnName("IsOn");
            });

            // The company's one business calendar (2026-11-15): no keys - its week and its holidays are the calendar's.
            modelBuilder.Entity<BusinessCalendar>(entity =>
            {
                entity.Property(e => e.Timezone).HasColumnName("TimeZone");
            });

            modelBuilder.Entity<BusinessCalendarHour>(entity =>
            {
                entity.Property(e => e.Weekday).HasColumnName("Weekday").HasConversion<string>();
                entity.Property(e => e.Starttime).HasColumnName("StartTime");
                entity.Property(e => e.Endtime).HasColumnName("EndTime");
            });

            modelBuilder.Entity<BusinessCalendarHoliday>(entity =>
            {
                entity.Property(e => e.Firstday).HasColumnName("FirstDay");
                entity.Property(e => e.Lastday).HasColumnName("LastDay");
                entity.Property(e => e.Offfrom).HasColumnName("OffFrom");
                entity.Property(e => e.Everyyear).HasColumnName("EveryYear");
            });

            modelBuilder.Entity<Actor>(entity =>
            {
                entity.Property(e => e.Actortype).HasColumnName("ActorType").HasConversion<string>();
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                // A person's actor and the person share the Id (Users.Id -> Actors.Id).
                entity.HasOne(d => d.User).WithOne(p => p.Actor)
                      .HasForeignKey<User>(p => p.Id)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_Users_Actor");
            });

            modelBuilder.Entity<User>(entity =>
            {
                entity.Property(e => e.Email).HasColumnName("Email");
                entity.Property(e => e.Passwordhash).HasColumnName("PasswordHash");
                entity.Property(e => e.Securitystamp).HasColumnName("SecurityStamp");
                entity.Property(e => e.Authenticatorkey).HasColumnName("AuthenticatorKey");
                entity.Property(e => e.Recoverycodes).HasColumnName("RecoveryCodes");
                entity.Property(e => e.Availability).HasColumnName("Availability").HasConversion<string>();
                entity.Property(e => e.Firstname).HasColumnName("FirstName");
                entity.Property(e => e.Lastname).HasColumnName("LastName");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.Property(e => e.Updatedat).HasColumnName("UpdatedAt");
                entity.HasOne(d => d.Position).WithMany(p => p.Users)
                      .HasForeignKey(d => d.Positionid)
                      .HasConstraintName("FK_Users_Position");
                entity.Property(e => e.Photofileid).HasColumnName("PhotoFileId");
                entity.HasOne(d => d.PhotoFile).WithMany()
                      .HasForeignKey(d => d.Photofileid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_Users_PhotoFile");

            });

            modelBuilder.Entity<WorkflowInstance>(entity =>
            {
                entity.Property(e => e.Status).HasColumnName("Status").HasConversion<string>();
                entity.Property(e => e.Formdata).HasColumnName("FormData");
                entity.Property(e => e.Startedat).HasColumnName("StartedAt");
                entity.Property(e => e.Completedat).HasColumnName("CompletedAt");
                entity.Property(e => e.Templateworkflowversionid).HasColumnName("TemplateWorkflowVersionId");
                entity.HasOne<TemplateWorkflowVersion>().WithMany()
                      .HasForeignKey(d => d.Templateworkflowversionid)
                      .HasConstraintName("FK_WfInstances_Version");
                // A sub-process points to the step row that started it (no navigation: the other way a row has its process).
                entity.Property(e => e.Parentworkflowstepid).HasColumnName("ParentWorkflowStepId");
                entity.HasOne<WorkflowStep>().WithMany()
                      .HasForeignKey(d => d.Parentworkflowstepid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_WfInstances_ParentStep");
                // Started from a ticket (no navigation: the ticket's page asks for its processes).
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                entity.HasOne<ProjectTicket>().WithMany()
                      .HasForeignKey(d => d.Projectticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_WfInstances_ProjectTicket");
                // Given by the database (the sequence RequestNumbers, its default in AppDbContextSchema.cs) on insert and read back.
                entity.Property(e => e.Requestnumber).HasColumnName("RequestNumber").ValueGeneratedOnAdd();
                entity.HasOne(d => d.User).WithMany(p => p.WorkflowInstances)
                      .HasForeignKey(d => d.Initiatoruserid)
                      .HasConstraintName("FK_WfInstances_Initiator");
                entity.HasOne(d => d.TemplateWorkflow).WithMany(p => p.WorkflowInstances)
                      .HasForeignKey(d => d.Templateworkflowid)
                      .HasConstraintName("FK_WfInstances_Template");

            });

            modelBuilder.Entity<WorkflowStepAction>(entity =>
            {
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.Property(e => e.Actorid).HasColumnName("ActorId");
                entity.HasOne(d => d.TemplateWorkflowStepAction).WithMany(p => p.WorkflowStepActions)
                      .HasForeignKey(d => d.Templateworkflowstepactionid)
                      .HasConstraintName("FK_WfStepActions_TemplateAction");
                entity.HasOne(d => d.Actor).WithMany()
                      .HasForeignKey(d => d.Actorid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_WfStepActions_Actor");

            });

            modelBuilder.Entity<TemplateWorkflowVersion>(entity =>
            {
                entity.Property(e => e.Templateworkflowid).HasColumnName("TemplateWorkflowId");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.Property(e => e.Isactive).HasColumnName("IsActive");
                entity.HasOne(d => d.TemplateWorkflow).WithMany()
                      .HasForeignKey(d => d.Templateworkflowid)
                      .HasConstraintName("FK_TplWfVersions_Template");
            });

            modelBuilder.Entity<WorkflowStep>(entity =>
            {
                entity.Property(e => e.Id).HasColumnName("Id");
                entity.Property(e => e.Timerproblem).HasColumnName("TimerProblem");
                entity.Property(e => e.Delegationassignmentid).HasColumnName("DelegationAssignmentId");
                // A task is taken once: saving a row whose action was set by someone else meanwhile fails (ConcurrentChangeException).
                entity.Property(e => e.Workflowstepactionid).IsConcurrencyToken();
                entity.HasOne(d => d.DelegationAssignment).WithMany()
                      .HasForeignKey(d => d.Delegationassignmentid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_WfSteps_DelegationAssignment");
                entity.Property(e => e.Createdat).HasColumnName("CreatedAt");
                entity.HasOne(d => d.WorkflowStepAction).WithMany(p => p.WorkflowSteps)
                      .HasForeignKey(d => d.Workflowstepactionid)
                      .HasConstraintName("FK_WfSteps_Action");
                entity.HasOne(d => d.WorkflowInstance).WithMany(p => p.WorkflowSteps)
                      .HasForeignKey(d => d.Workflowinstanceid)
                      .HasConstraintName("FK_WfSteps_Instance");
                entity.HasOne(d => d.TemplateWorkflowStep).WithMany(p => p.WorkflowSteps)
                      .HasForeignKey(d => d.Templateworkflowstepid)
                      .HasConstraintName("FK_WfSteps_TemplateStep");
                entity.Property(e => e.Templateworkflowtransitionid).HasColumnName("TemplateWorkflowTransitionId");
                entity.HasOne(d => d.TemplateWorkflowTransition).WithMany()
                      .HasForeignKey(d => d.Templateworkflowtransitionid)
                      .HasConstraintName("FK_WfSteps_Transition");
                entity.Property(e => e.Fieldvalues).HasColumnName("FieldValues");
                entity.Property(e => e.Searchtext).HasColumnName("SearchText");

            });

            // ---- Work tracking: the shared definitions, then a project's own tables ----

            modelBuilder.Entity<TicketType>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.HasOne<Project>().WithMany()
                      .HasForeignKey(d => d.Projectid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TicketTypes_Project");
                entity.Property(e => e.Kind).HasColumnName("Kind").HasConversion<string>();
                entity.Property(e => e.Sortorder).HasColumnName("SortOrder");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
            });

            modelBuilder.Entity<TicketPriority>(entity =>
            {
                entity.Property(e => e.Sortorder).HasColumnName("SortOrder");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
            });

            modelBuilder.Entity<TicketStatus>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.HasOne<Project>().WithMany()
                      .HasForeignKey(d => d.Projectid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TicketStatuses_Project");
                entity.Property(e => e.Category).HasColumnName("Category").HasConversion<string>();
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.Property(e => e.Ispassive).HasColumnName("IsPassive");
                entity.Property(e => e.Notifyassignmentid).HasColumnName("NotifyAssignmentId");
                // Who hears a ticket moved into it: an assignment of its own (cleared before the assignment goes).
                entity.HasOne<Assignment>().WithMany()
                      .HasForeignKey(d => d.Notifyassignmentid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TicketStatuses_NotifyList");
            });

            modelBuilder.Entity<TicketWorkflow>(entity =>
            {
                entity.Property(e => e.Initialstatusid).HasColumnName("InitialStatusId");
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.HasOne(d => d.InitialStatus).WithMany()
                      .HasForeignKey(d => d.Initialstatusid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TicketWorkflows_InitialStatus");
                // A project's own workflow (the relation also orders the inserts: a new project before its copy).
                entity.HasOne<Project>().WithMany()
                      .HasForeignKey(d => d.Projectid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TicketWorkflows_Project");
            });

            // Labels, links, time, custom fields (0043; screens 2026-10-30).
            modelBuilder.Entity<TicketLinkType>(entity =>
            {
                entity.Property(e => e.Outwardname).HasColumnName("OutwardName");
                entity.Property(e => e.Inwardname).HasColumnName("InwardName");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
            });

            modelBuilder.Entity<TicketField>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.HasOne<Project>().WithMany()
                      .HasForeignKey(d => d.Projectid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TicketFields_Project");
                entity.Property(e => e.Datatype).HasColumnName("DataType").HasConversion<string>();
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.HasMany(d => d.Options).WithOne()
                      .HasForeignKey(d => d.Ticketfieldid)
                      .HasConstraintName("FK_TicketFieldOptions_Field");
            });

            modelBuilder.Entity<TicketFieldOption>(entity =>
            {
                entity.Property(e => e.Ticketfieldid).HasColumnName("TicketFieldId");
                entity.Property(e => e.Sortorder).HasColumnName("SortOrder");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
            });

            // P3 (2026-11-06): resolutions, versions, components, votes, web links, comment reactions.
            modelBuilder.Entity<TicketResolution>(entity =>
            {
                entity.Property(e => e.Sortorder).HasColumnName("SortOrder");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
            });

            modelBuilder.Entity<ProjectVersion>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.Property(e => e.Startdate).HasColumnName("StartDate");
                entity.Property(e => e.Releasedate).HasColumnName("ReleaseDate");
                entity.Property(e => e.Isreleased).HasColumnName("IsReleased");
                entity.Property(e => e.Isarchived).HasColumnName("IsArchived");
                entity.Property(e => e.Sortorder).HasColumnName("SortOrder");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.HasOne<Project>().WithMany()
                      .HasForeignKey(d => d.Projectid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjVersions_Project");
            });

            modelBuilder.Entity<ProjectTicketVersion>(entity =>
            {
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                entity.Property(e => e.Projectversionid).HasColumnName("ProjectVersionId");
                entity.HasOne<ProjectTicket>().WithMany()
                      .HasForeignKey(d => d.Projectticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketVersions_Ticket");
                entity.HasOne<ProjectVersion>().WithMany()
                      .HasForeignKey(d => d.Projectversionid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketVersions_Version");
            });

            modelBuilder.Entity<ProjectComponent>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.Property(e => e.Leaduserid).HasColumnName("LeadUserId");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.HasOne<Project>().WithMany()
                      .HasForeignKey(d => d.Projectid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjComponents_Project");
                entity.HasOne<User>().WithMany()
                      .HasForeignKey(d => d.Leaduserid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjComponents_Lead");
            });

            modelBuilder.Entity<ProjectTicketComponent>(entity =>
            {
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                entity.Property(e => e.Projectcomponentid).HasColumnName("ProjectComponentId");
                entity.HasOne<ProjectTicket>().WithMany()
                      .HasForeignKey(d => d.Projectticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketComponents_Ticket");
                entity.HasOne<ProjectComponent>().WithMany()
                      .HasForeignKey(d => d.Projectcomponentid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketComponents_Component");
            });

            modelBuilder.Entity<ProjectTicketVote>(entity =>
            {
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                entity.Property(e => e.Userid).HasColumnName("UserId");
                entity.HasOne<ProjectTicket>().WithMany()
                      .HasForeignKey(d => d.Projectticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketVotes_Ticket");
                entity.HasOne<User>().WithMany()
                      .HasForeignKey(d => d.Userid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketVotes_User");
            });

            modelBuilder.Entity<ProjectTicketWebLink>(entity =>
            {
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                entity.Property(e => e.Actorid).HasColumnName("ActorId");
                entity.HasOne<ProjectTicket>().WithMany()
                      .HasForeignKey(d => d.Projectticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketWebLinks_Ticket");
                entity.HasOne<Actor>().WithMany()
                      .HasForeignKey(d => d.Actorid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketWebLinks_Actor");
            });

            modelBuilder.Entity<ProjectTicketCommentReaction>(entity =>
            {
                entity.Property(e => e.Projectticketcommentid).HasColumnName("ProjectTicketCommentId");
                entity.Property(e => e.Userid).HasColumnName("UserId");
                entity.HasOne<ProjectTicketComment>().WithMany()
                      .HasForeignKey(d => d.Projectticketcommentid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketCommentReactions_Comment");
                entity.HasOne<User>().WithMany()
                      .HasForeignKey(d => d.Userid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketCommentReactions_User");
            });

            modelBuilder.Entity<ProjectFilter>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.Property(e => e.Userid).HasColumnName("UserId");
                entity.Property(e => e.Isshared).HasColumnName("IsShared");
                entity.HasOne<Project>().WithMany()
                      .HasForeignKey(d => d.Projectid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjFilters_Project");
                entity.HasOne<User>().WithMany()
                      .HasForeignKey(d => d.Userid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjFilters_User");
            });

            modelBuilder.Entity<ProjectTicketFormerKey>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                entity.HasOne<Project>().WithMany()
                      .HasForeignKey(d => d.Projectid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketFormerKeys_Project");
                entity.HasOne<ProjectTicket>().WithMany()
                      .HasForeignKey(d => d.Projectticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketFormerKeys_Ticket");
            });

            modelBuilder.Entity<ProjectLabel>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
            });

            modelBuilder.Entity<ProjectTicketLabel>(entity =>
            {
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                entity.Property(e => e.Projectlabelid).HasColumnName("ProjectLabelId");
                entity.HasOne(d => d.Label).WithMany()
                      .HasForeignKey(d => d.Projectlabelid)
                      .HasConstraintName("FK_ProjTicketLabels_Label");
                entity.HasOne<ProjectTicket>().WithMany()
                      .HasForeignKey(d => d.Projectticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketLabels_Ticket");
            });

            modelBuilder.Entity<ProjectTicketLink>(entity =>
            {
                entity.Property(e => e.Sourceticketid).HasColumnName("SourceTicketId");
                entity.Property(e => e.Targetticketid).HasColumnName("TargetTicketId");
                entity.Property(e => e.Ticketlinktypeid).HasColumnName("TicketLinkTypeId");
                entity.Property(e => e.Actorid).HasColumnName("ActorId");
                entity.HasOne(d => d.LinkType).WithMany()
                      .HasForeignKey(d => d.Ticketlinktypeid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketLinks_Type");
                entity.HasOne(d => d.Source).WithMany()
                      .HasForeignKey(d => d.Sourceticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketLinks_Source");
                entity.HasOne(d => d.Target).WithMany()
                      .HasForeignKey(d => d.Targetticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketLinks_Target");
            });

            modelBuilder.Entity<ProjectTicketWorklog>(entity =>
            {
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                entity.Property(e => e.Userid).HasColumnName("UserId");
                entity.Property(e => e.Startedat).HasColumnName("StartedAt");
                entity.HasOne(d => d.User).WithMany()
                      .HasForeignKey(d => d.Userid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketWorklogs_User");
                entity.HasOne<ProjectTicket>().WithMany()
                      .HasForeignKey(d => d.Projectticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketWorklogs_Ticket");
            });

            modelBuilder.Entity<TicketSetupField>(entity =>
            {
                entity.Property(e => e.Ticketsetupid).HasColumnName("TicketSetupId");
                entity.Property(e => e.Tickettypeid).HasColumnName("TicketTypeId");
                entity.Property(e => e.Ticketfieldid).HasColumnName("TicketFieldId");
                entity.Property(e => e.Isrequired).HasColumnName("IsRequired");
                entity.Property(e => e.Sortorder).HasColumnName("SortOrder");
                // Modeled so EF deletes a type's fields before the setup stops using the type.
                entity.HasOne<TicketSetupType>().WithMany()
                      .HasForeignKey(e => new { e.Ticketsetupid, e.Tickettypeid })
                      .HasConstraintName("FK_TicketSetupFields_SetupType");
            });

            modelBuilder.Entity<TicketSetup>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.HasOne<Project>().WithMany()
                      .HasForeignKey(d => d.Projectid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TicketSetups_Project");
            });

            modelBuilder.Entity<ProjectTicketFieldValue>(entity =>
            {
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                entity.Property(e => e.Ticketfieldid).HasColumnName("TicketFieldId");
                entity.Property(e => e.Textvalue).HasColumnName("TextValue");
                entity.Property(e => e.Numbervalue).HasColumnName("NumberValue").HasPrecision(19, 4);
                entity.Property(e => e.Datevalue).HasColumnName("DateValue");
                entity.Property(e => e.Boolvalue).HasColumnName("BoolValue");
                entity.Property(e => e.Ticketfieldoptionid).HasColumnName("TicketFieldOptionId");
                entity.Property(e => e.Userid).HasColumnName("UserId");
                // Modeled (no navigation) so a new ticket is saved before its values (a copy writes both at once).
                entity.HasOne<ProjectTicket>().WithMany()
                      .HasForeignKey(d => d.Projectticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketFieldValues_Ticket");
            });

            modelBuilder.Entity<ProjectFormerCode>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.HasOne<Project>().WithMany()
                      .HasForeignKey(d => d.Projectid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjFormerCodes_Project");
            });

            modelBuilder.Entity<TicketWorkflowTransition>(entity =>
            {
                entity.Property(e => e.Ticketworkflowid).HasColumnName("TicketWorkflowId");
                entity.Property(e => e.Fromstatusid).HasColumnName("FromStatusId");
                entity.Property(e => e.Tostatusid).HasColumnName("ToStatusId");
                entity.HasOne(d => d.TicketWorkflow).WithMany(p => p.Transitions)
                      .HasForeignKey(d => d.Ticketworkflowid)
                      .HasConstraintName("FK_TicketWfTransitions_Workflow");
                entity.HasOne(d => d.FromStatus).WithMany()
                      .HasForeignKey(d => d.Fromstatusid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TicketWfTransitions_FromStatus");
                entity.HasOne(d => d.ToStatus).WithMany()
                      .HasForeignKey(d => d.Tostatusid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TicketWfTransitions_ToStatus");
                // Who may take the move (2026-12-10; the relation also orders the writes: a new list before the move points at it).
                entity.Property(e => e.Assignmentid).HasColumnName("AssignmentId");
                entity.HasOne(d => d.Assignment).WithMany()
                      .HasForeignKey(d => d.Assignmentid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TicketWfTransitions_Assignment");
            });

            modelBuilder.Entity<CompanySetting>(entity =>
            {
                entity.Property(e => e.Codehostkind).HasColumnName("CodeHostKind");
                entity.Property(e => e.Codehostsecret).HasColumnName("CodeHostSecret");
            });

            modelBuilder.Entity<CodeItem>(entity =>
            {
                entity.Property(e => e.Sourcebranch).HasColumnName("SourceBranch");
                entity.Property(e => e.Targetbranch).HasColumnName("TargetBranch");
            });

            modelBuilder.Entity<ProjectTicketCodeItem>(entity =>
            {
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                entity.Property(e => e.Codeitemid).HasColumnName("CodeItemId");
                entity.HasOne<ProjectTicket>().WithMany()
                      .HasForeignKey(d => d.Projectticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketCodeItems_Ticket");
                entity.HasOne<CodeItem>().WithMany()
                      .HasForeignKey(d => d.Codeitemid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketCodeItems_Item");
            });

            modelBuilder.Entity<TicketWorkflowPlace>(entity =>
            {
                entity.Property(e => e.Ticketworkflowid).HasColumnName("TicketWorkflowId");
                entity.Property(e => e.Ticketstatusid).HasColumnName("TicketStatusId");
                entity.HasOne(d => d.TicketWorkflow).WithMany(p => p.Places)
                      .HasForeignKey(d => d.Ticketworkflowid)
                      .HasConstraintName("FK_TicketWfPlaces_Workflow");
                entity.HasOne(d => d.TicketStatus).WithMany()
                      .HasForeignKey(d => d.Ticketstatusid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TicketWfPlaces_Status");
            });

            modelBuilder.Entity<Project>(entity =>
            {
                entity.Property(e => e.Leaduserid).HasColumnName("LeadUserId");
                entity.Property(e => e.Ticketsetupid).HasColumnName("TicketSetupId");
                entity.Property(e => e.Projectcategoryid).HasColumnName("ProjectCategoryId");
                entity.Property(e => e.Isarchived).HasColumnName("IsArchived");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.HasOne(d => d.LeadUser).WithMany()
                      .HasForeignKey(d => d.Leaduserid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_Projects_LeadUser");
                entity.HasOne<TicketSetup>().WithMany()
                      .HasForeignKey(d => d.Ticketsetupid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_Projects_Setup");
                entity.HasOne<ProjectCategory>().WithMany()
                      .HasForeignKey(d => d.Projectcategoryid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_Projects_Category");
                entity.HasMany(d => d.Features).WithOne()
                      .HasForeignKey(f => f.Projectid)
                      .HasConstraintName("FK_ProjFeatures_Project");
            });

            modelBuilder.Entity<ProjectFeature>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.Property(e => e.Feature).HasColumnName("Feature").HasConversion<string>();
            });

            modelBuilder.Entity<ProjectCategory>(entity =>
            {
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
            });

            modelBuilder.Entity<ProjectTemplate>(entity =>
            {
                entity.Property(e => e.Family).HasColumnName("Family").HasConversion<string>();
                entity.Property(e => e.Ticketworkflowid).HasColumnName("TicketWorkflowId");
                entity.Property(e => e.Sortorder).HasColumnName("SortOrder");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.HasOne<TicketWorkflow>().WithMany()
                      .HasForeignKey(d => d.Ticketworkflowid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTemplates_Workflow");
                entity.HasMany(d => d.Types).WithOne()
                      .HasForeignKey(t => t.Projecttemplateid)
                      .HasConstraintName("FK_ProjTemplateTypes_Template");
                entity.HasMany(d => d.Features).WithOne()
                      .HasForeignKey(f => f.Projecttemplateid)
                      .HasConstraintName("FK_ProjTemplateFeatures_Template");
            });

            modelBuilder.Entity<ProjectTemplateType>(entity =>
            {
                entity.Property(e => e.Projecttemplateid).HasColumnName("ProjectTemplateId");
                entity.Property(e => e.Tickettypeid).HasColumnName("TicketTypeId");
                entity.HasOne<TicketType>().WithMany()
                      .HasForeignKey(d => d.Tickettypeid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTemplateTypes_Type");
            });

            modelBuilder.Entity<ProjectTemplateFeature>(entity =>
            {
                entity.Property(e => e.Projecttemplateid).HasColumnName("ProjectTemplateId");
                entity.Property(e => e.Feature).HasColumnName("Feature").HasConversion<string>();
            });

            modelBuilder.Entity<TicketSetupType>(entity =>
            {
                entity.Property(e => e.Ticketsetupid).HasColumnName("TicketSetupId");
                entity.Property(e => e.Tickettypeid).HasColumnName("TicketTypeId");
                entity.Property(e => e.Ticketworkflowid).HasColumnName("TicketWorkflowId");
                entity.HasOne(d => d.TicketSetup).WithMany(s => s.Types)
                      .HasForeignKey(d => d.Ticketsetupid)
                      .HasConstraintName("FK_TicketSetupTypes_Setup");
                entity.HasOne(d => d.TicketType).WithMany()
                      .HasForeignKey(d => d.Tickettypeid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TicketSetupTypes_Type");
                entity.HasOne(d => d.TicketWorkflow).WithMany()
                      .HasForeignKey(d => d.Ticketworkflowid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_TicketSetupTypes_Workflow");
            });

            modelBuilder.Entity<ProjectTicket>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.Property(e => e.Tickettypeid).HasColumnName("TicketTypeId");
                entity.Property(e => e.Ticketpriorityid).HasColumnName("TicketPriorityId");
                // A ticket is moved by one person at a time: saving one whose status was changed by someone else meanwhile fails (ConcurrentChangeException).
                entity.Property(e => e.Ticketstatusid).HasColumnName("TicketStatusId").IsConcurrencyToken();
                entity.Property(e => e.Parentticketid).HasColumnName("ParentTicketId");
                entity.Property(e => e.Duedate).HasColumnName("DueDate");
                entity.Property(e => e.Reporteruserid).HasColumnName("ReporterUserId");
                entity.Property(e => e.Owneruserid).HasColumnName("OwnerUserId");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.Property(e => e.Projectsprintid).HasColumnName("ProjectSprintId");
                entity.Property(e => e.Backlogrank).HasColumnName("BacklogRank");
                entity.Property(e => e.Storypoints).HasColumnName("StoryPoints").HasPrecision(5, 1);
                entity.Property(e => e.Estimateminutes).HasColumnName("EstimateMinutes");
                entity.Property(e => e.Watchassignmentid).HasColumnName("WatchAssignmentId");
                entity.Property(e => e.Searchtext).HasColumnName("SearchText");
                entity.Property(e => e.Ticketresolutionid).HasColumnName("TicketResolutionId");
                entity.Property(e => e.Startdate).HasColumnName("StartDate");
                entity.Property(e => e.Isflagged).HasColumnName("IsFlagged");
                entity.Property(e => e.Remainingminutes).HasColumnName("RemainingMinutes");
                entity.HasOne<TicketResolution>().WithMany()
                      .HasForeignKey(d => d.Ticketresolutionid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTickets_Resolution");
                entity.HasOne(d => d.Project).WithMany()
                      .HasForeignKey(d => d.Projectid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTickets_Project");
                entity.HasOne(d => d.TicketType).WithMany()
                      .HasForeignKey(d => d.Tickettypeid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTickets_Type");
                entity.HasOne(d => d.TicketPriority).WithMany()
                      .HasForeignKey(d => d.Ticketpriorityid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTickets_Priority");
                entity.HasOne(d => d.TicketStatus).WithMany()
                      .HasForeignKey(d => d.Ticketstatusid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTickets_Status");
                entity.HasOne(d => d.Parent).WithMany(p => p.Children)
                      .HasForeignKey(d => d.Parentticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTickets_Parent");
                // In the database the key it points to also holds the project (a ticket and its sprint are the same project's).
                entity.HasOne(d => d.Sprint).WithMany()
                      .HasForeignKey(d => d.Projectsprintid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTickets_Sprint");
                entity.HasOne(d => d.Reporter).WithMany()
                      .HasForeignKey(d => d.Reporteruserid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTickets_Reporter");
                entity.HasOne(d => d.Owner).WithMany()
                      .HasForeignKey(d => d.Owneruserid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTickets_Owner");
                // Its watchers' list (the relation also orders the writes: a new list before the ticket points at it).
                entity.HasOne<Assignment>().WithMany()
                      .HasForeignKey(d => d.Watchassignmentid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTickets_WatchAssignment");
            });

            modelBuilder.Entity<ProjectSprint>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.Property(e => e.Enddate).HasColumnName("EndDate");
                entity.Property(e => e.Startedat).HasColumnName("StartedAt");
                entity.Property(e => e.Completedat).HasColumnName("CompletedAt");
                entity.HasOne(d => d.Project).WithMany()
                      .HasForeignKey(d => d.Projectid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjSprints_Project");
            });

            modelBuilder.Entity<ProjectTicketComment>(entity =>
            {
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                entity.Property(e => e.Actorid).HasColumnName("ActorId");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.Property(e => e.Searchtext).HasColumnName("SearchText");
                entity.HasOne(d => d.Ticket).WithMany(p => p.Comments)
                      .HasForeignKey(d => d.Projectticketid)
                      .HasConstraintName("FK_ProjTicketComments_Ticket");
                entity.HasOne(d => d.Actor).WithMany()
                      .HasForeignKey(d => d.Actorid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketComments_Actor");
            });

            modelBuilder.Entity<ProjectTicketFile>(entity =>
            {
                entity.Property(e => e.Fileid).HasColumnName("FileId");
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                // The link and its file share the Id: a file is one ticket's.
                entity.HasOne(d => d.File).WithOne()
                      .HasForeignKey<ProjectTicketFile>(d => d.Fileid)
                      .HasConstraintName("FK_ProjTicketFiles_File");
                entity.HasOne(d => d.Ticket).WithMany(p => p.Files)
                      .HasForeignKey(d => d.Projectticketid)
                      .HasConstraintName("FK_ProjTicketFiles_Ticket");
            });

            modelBuilder.Entity<ProjectTicketChange>(entity =>
            {
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                entity.Property(e => e.Actorid).HasColumnName("ActorId");
                entity.Property(e => e.Oldstatusid).HasColumnName("OldStatusId");
                entity.HasOne(d => d.Ticket).WithMany(p => p.Changes)
                      .HasForeignKey(d => d.Projectticketid)
                      .HasConstraintName("FK_ProjTicketChanges_Ticket");
                entity.HasOne(d => d.Actor).WithMany()
                      .HasForeignKey(d => d.Actorid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketChanges_Actor");
                entity.HasOne(d => d.OldStatus).WithMany()
                      .HasForeignKey(d => d.Oldstatusid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketChanges_OldStatus");
            });

            modelBuilder.Entity<ProjectTicketChangeItem>(entity =>
            {
                entity.Property(e => e.Projectticketchangeid).HasColumnName("ProjectTicketChangeId");
                entity.Property(e => e.Oldvalue).HasColumnName("OldValue");
                entity.HasOne(d => d.Change).WithMany(p => p.Items)
                      .HasForeignKey(d => d.Projectticketchangeid)
                      .HasConstraintName("FK_ProjTicketChangeItems_Change");
            });

            modelBuilder.Entity<ProjectTicketMention>(entity =>
            {
                entity.Property(e => e.Projectticketid).HasColumnName("ProjectTicketId");
                entity.Property(e => e.Projectticketcommentid).HasColumnName("ProjectTicketCommentId");
                entity.Property(e => e.Projectticketchangeid).HasColumnName("ProjectTicketChangeId");
                entity.Property(e => e.Userid).HasColumnName("UserId");
                entity.HasOne(d => d.Ticket).WithMany()
                      .HasForeignKey(d => d.Projectticketid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketMentions_Ticket");
                entity.HasOne(d => d.Comment).WithMany()
                      .HasForeignKey(d => d.Projectticketcommentid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketMentions_Comment");
                entity.HasOne(d => d.Change).WithMany()
                      .HasForeignKey(d => d.Projectticketchangeid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketMentions_Change");
                entity.HasOne(d => d.User).WithMany()
                      .HasForeignKey(d => d.Userid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ProjTicketMentions_User");
            });

            modelBuilder.Entity<NotificationRead>(entity =>
            {
                entity.Property(e => e.Userid).HasColumnName("UserId").ValueGeneratedNever();
                entity.Property(e => e.Readat).HasColumnName("ReadAt");
                entity.HasOne(d => d.User).WithOne()
                      .HasForeignKey<NotificationRead>(d => d.Userid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_NotificationReads_User");
            });

            modelBuilder.Entity<ProjectBoardColumn>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.Property(e => e.Sortorder).HasColumnName("SortOrder");
                entity.Property(e => e.Wiplimit).HasColumnName("WipLimit");
                entity.HasOne(d => d.Project).WithMany(p => p.BoardColumns)
                      .HasForeignKey(d => d.Projectid)
                      .HasConstraintName("FK_ProjBoardColumns_Project");
            });

            modelBuilder.Entity<ProjectBoardColumnStatus>(entity =>
            {
                entity.Property(e => e.Projectid).HasColumnName("ProjectId");
                entity.Property(e => e.Ticketstatusid).HasColumnName("TicketStatusId");
                entity.Property(e => e.Projectboardcolumnid).HasColumnName("ProjectBoardColumnId");
                // In the database the key it points to also holds the project (the column is the same project's).
                entity.HasOne(d => d.Column).WithMany(p => p.Statuses)
                      .HasForeignKey(d => d.Projectboardcolumnid)
                      .HasConstraintName("FK_ProjBoardColumnStatuses_Column");
                entity.HasOne(d => d.TicketStatus).WithMany()
                      .HasForeignKey(d => d.Ticketstatusid)
                      .HasConstraintName("FK_ProjBoardColumnStatuses_Status");
            });

            modelBuilder.Entity<Channel>(entity =>
            {
                entity.Property(e => e.Kind).HasColumnName("Kind").HasConversion<string>();
                entity.Property(e => e.Assignmentid).HasColumnName("AssignmentId");
                entity.Property(e => e.Archivedat).HasColumnName("ArchivedAt");
                entity.HasOne(d => d.Assignment).WithMany()
                      .HasForeignKey(d => d.Assignmentid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_Channels_Assignment");
            });

            modelBuilder.Entity<ChannelMember>(entity =>
            {
                entity.Property(e => e.Channelid).HasColumnName("ChannelId");
                entity.Property(e => e.Userid).HasColumnName("UserId");
                entity.Property(e => e.Lastreadnumber).HasColumnName("LastReadNumber");
                entity.Property(e => e.Mutedat).HasColumnName("MutedAt");
                entity.HasOne(d => d.Channel).WithMany(p => p.Members)
                      .HasForeignKey(d => d.Channelid)
                      .HasConstraintName("FK_ChanMembers_Channel");
                entity.HasOne(d => d.User).WithMany()
                      .HasForeignKey(d => d.Userid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ChanMembers_User");
            });

            modelBuilder.Entity<ChannelMessage>(entity =>
            {
                entity.Property(e => e.Channelid).HasColumnName("ChannelId");
                entity.Property(e => e.Actorid).HasColumnName("ActorId");
                entity.Property(e => e.Isdeleted).HasColumnName("IsDeleted");
                entity.Property(e => e.Parentmessageid).HasColumnName("ParentMessageId");
                entity.Property(e => e.Pinnedat).HasColumnName("PinnedAt");
                entity.Property(e => e.Searchtext).HasColumnName("SearchText");
                entity.HasOne(d => d.Channel).WithMany(p => p.Messages)
                      .HasForeignKey(d => d.Channelid)
                      .HasConstraintName("FK_ChanMessages_Channel");
                entity.HasOne(d => d.Actor).WithMany()
                      .HasForeignKey(d => d.Actorid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ChanMessages_Actor");
                entity.HasOne(d => d.Parent).WithMany()
                      .HasForeignKey(d => d.Parentmessageid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ChanMessages_Parent");
            });

            modelBuilder.Entity<ChannelMessageReaction>(entity =>
            {
                entity.Property(e => e.Channelmessageid).HasColumnName("ChannelMessageId");
                entity.Property(e => e.Userid).HasColumnName("UserId");
                entity.HasOne(d => d.Message).WithMany(p => p.Reactions)
                      .HasForeignKey(d => d.Channelmessageid)
                      .HasConstraintName("FK_ChanMsgReactions_Message");
                entity.HasOne(d => d.User).WithMany()
                      .HasForeignKey(d => d.Userid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ChanMsgReactions_User");
            });

            modelBuilder.Entity<ChannelMessageFile>(entity =>
            {
                entity.Property(e => e.Fileid).HasColumnName("FileId");
                entity.Property(e => e.Channelmessageid).HasColumnName("ChannelMessageId");
                // The link and its file share the Id: a file is one message's.
                entity.HasOne(d => d.File).WithOne()
                      .HasForeignKey<ChannelMessageFile>(d => d.Fileid)
                      .HasConstraintName("FK_ChanMsgFiles_File");
                entity.HasOne(d => d.Message).WithMany(p => p.Files)
                      .HasForeignKey(d => d.Channelmessageid)
                      .HasConstraintName("FK_ChanMsgFiles_Message");
            });

            modelBuilder.Entity<ChannelMessageMention>(entity =>
            {
                entity.Property(e => e.Channelmessageid).HasColumnName("ChannelMessageId");
                entity.Property(e => e.Userid).HasColumnName("UserId");
                entity.HasOne(d => d.Message).WithMany(p => p.Mentions)
                      .HasForeignKey(d => d.Channelmessageid)
                      .HasConstraintName("FK_ChanMsgMentions_Message");
                entity.HasOne(d => d.User).WithMany()
                      .HasForeignKey(d => d.Userid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_ChanMsgMentions_User");
            });

            modelBuilder.Entity<ChannelMessageVersion>(entity =>
            {
                entity.Property(e => e.Channelmessageid).HasColumnName("ChannelMessageId");
                entity.HasOne(d => d.Message).WithMany(p => p.Versions)
                      .HasForeignKey(d => d.Channelmessageid)
                      .HasConstraintName("FK_ChanMsgVersions_Message");
            });

            modelBuilder.Entity<Meeting>(entity =>
            {
                entity.Property(e => e.Channelmessageid).HasColumnName("ChannelMessageId");
                entity.Property(e => e.Endedat).HasColumnName("EndedAt");
                // A card's one meeting.
                entity.HasOne(d => d.Message).WithOne()
                      .HasForeignKey<Meeting>(d => d.Channelmessageid)
                      .HasConstraintName("FK_Meetings_Message");
            });

            modelBuilder.Entity<MeetingParticipant>(entity =>
            {
                entity.Property(e => e.Meetingid).HasColumnName("MeetingId");
                entity.Property(e => e.Actorid).HasColumnName("ActorId");
                entity.Property(e => e.Joinedat).HasColumnName("JoinedAt");
                entity.Property(e => e.Leftat).HasColumnName("LeftAt");
                entity.HasOne(d => d.Meeting).WithMany(p => p.Participants)
                      .HasForeignKey(d => d.Meetingid)
                      .HasConstraintName("FK_MeetingParts_Meeting");
                entity.HasOne(d => d.Actor).WithMany()
                      .HasForeignKey(d => d.Actorid)
                      .OnDelete(DeleteBehavior.ClientSetNull)
                      .HasConstraintName("FK_MeetingParts_Actor");
            });

            // What the database has beyond the relationships: lengths, named defaults, checks, indexes (AppDbContextSchema.cs).
            ConfigureSchema(modelBuilder);

            // The rows' own times are named the same in every table, whichever entity has them. Every time in the
            // schema is UTC, so it is read back marked as UTC: an answer then writes it with its "Z" and a phone or a
            // browser in any time zone shows the same moment (one place, instead of each screen marking its own).
            foreach (var entity in modelBuilder.Model.GetEntityTypes())
            {
                entity.FindProperty("Createdat")?.SetColumnName("CreatedAt");
                entity.FindProperty("Updatedat")?.SetColumnName("UpdatedAt");
                foreach (var property in entity.GetProperties())
                    if ((Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) == typeof(DateTime))
                        property.SetValueConverter(ReadAsUtc);
            }

            KeepRuntimeBehaviour(modelBuilder);
            Engine.ConfigureModel(modelBuilder);
        }
    }
}