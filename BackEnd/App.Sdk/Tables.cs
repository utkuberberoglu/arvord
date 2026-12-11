namespace App.Sdk.Tables
{
    // The product's tables, read-only (SDK 1.3): request.Context.Query<T>() with one of these classes
    // is a LINQ query over that table; Where, OrderBy, Skip/Take, Count, Sum and join run in SQL.
    //
    //   var mine = request.Context.Query<WorkflowInstance>()
    //       .Where(i => i.InitiatorUserId == request.Context.Initiator.Id && i.Status == "Running")
    //       .OrderByDescending(i => i.StartedAt)
    //       .Take(20)
    //       .ToList();
    //
    // A class is its table's name in the singular; a property is its column's name. They are the
    // contract, not the tables: when the core changes a table, these stay as they are (they only grow).
    // Rows are copies; writing to them changes nothing. Deleted rows are included (IsDeleted).
    // Status-like columns are strings ("Running", "Published"), so a new value never breaks code.
    //
    // Every table of the product is here (SDK 1.17, 2026-11-09) but the chat's - its conversations, messages and meetings,
    // which even an administrator does not read - and the process schema's own records; no row has a sign-in secret (a password, a security stamp, a two-step
    // key, recovery codes, a computer's key, a phone's token).

    // ---- Organization ---------------------------------------------------------------------------

    public sealed class User
    {
        public Guid Id { get; init; }
        /// <summary>The e-mail: a person signs in with it (the user name column was removed in 2026-10).</summary>
        public string Username { get; init; } = string.Empty;
        public string Email { get; init; } = string.Empty;
        public string FirstName { get; init; } = string.Empty;
        public string LastName { get; init; } = string.Empty;
        public Guid? PositionId { get; init; }
        /// <summary>Soft delete (SDK 1.16): the row was deleted and stays for what points to it.</summary>
        public bool IsDeleted { get; init; }
        /// <summary>Not IsDeleted. Kept from before SDK 1.16, when this was the column.</summary>
        public bool IsActive { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        // SDK 1.17 (2026-11-09): the columns the table gained since.
        public string? Availability { get; init; }
        public Guid? PhotoFileId { get; init; }
    }

    public sealed class Position
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public Guid? DepartmentId { get; init; }
        public Guid? ManagerPositionId { get; init; }
        /// <summary>Soft delete (SDK 1.16): the row was deleted and stays for what points to it.</summary>
        public bool IsDeleted { get; init; }
        /// <summary>Not IsDeleted. Kept from before SDK 1.16, when this was the column.</summary>
        public bool IsActive { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    public sealed class Department
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public Guid? ParentDepartmentId { get; init; }
        public Guid? ManagerUserId { get; init; }
        public bool IsRoot { get; init; }
        /// <summary>Soft delete (SDK 1.16): the row was deleted and stays for what points to it.</summary>
        public bool IsDeleted { get; init; }
        /// <summary>Not IsDeleted. Kept from before SDK 1.16, when this was the column.</summary>
        public bool IsActive { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    public sealed class Delegation
    {
        public Guid Id { get; init; }
        public Guid FromUserId { get; init; }
        public Guid ToUserId { get; init; }
        public DateTime StartDate { get; init; }
        public DateTime EndDate { get; init; }
        /// <summary>Soft delete (SDK 1.16): the row was deleted and stays for what points to it.</summary>
        public bool IsDeleted { get; init; }
        /// <summary>Not IsDeleted. Kept from before SDK 1.16, when this was the column.</summary>
        public bool IsActive { get; init; }
        public DateTime CreatedAt { get; init; }
        // SDK 1.17 (2026-11-09): the columns the table gained since.
        public Guid AssignmentId { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    // ---- Permissions (IsGranted = false: left out, which always wins; since 2026-10-07 read from the rule's list) --

    /// <summary>
    /// A permission rule (SDK 1.11): its code, the process it is for (null: the general rule, which a process
    /// without its own rule follows). Nobody has it but the ones named in the user, position and department rows
    /// (SDK 1.12); a left-out row (IsGranted = false) always wins. Administrators - the people in the position the admin rule is given to - have every permission.
    /// </summary>
    public sealed class Permission
    {
        public Guid Id { get; init; }
        public string Code { get; init; } = string.Empty;
        [Obsolete("Permissions have no stored name since SDK 1.11 (2026-10-04); always null. The code names it.")]
        public string? Name { get; init; }
        public Guid? TemplateWorkflowId { get; init; }
        [Obsolete("Rules have no default since SDK 1.12 (2026-10-04): nobody has a permission but the ones named; always false.")]
        public bool IsOpenByDefault { get; init; }
        // SDK 1.17 (2026-11-09): the columns the table gained since.
        public Guid? AssignmentId { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        public Guid? ProjectId { get; init; }
    }

    public sealed class UserPermission
    {
        public Guid UserId { get; init; }
        public Guid PermissionId { get; init; }
        public bool IsGranted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    public sealed class PositionPermission
    {
        public Guid PositionId { get; init; }
        public Guid PermissionId { get; init; }
        public bool IsGranted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    public sealed class DepartmentPermission
    {
        public Guid DepartmentId { get; init; }
        public Guid PermissionId { get; init; }
        public bool IsGranted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    // ---- Process design ---------------------------------------------------------------------------

    public sealed class TemplateWorkflow
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        /// <summary>Soft delete (SDK 1.16): the row was deleted and stays for what points to it.</summary>
        public bool IsDeleted { get; init; }
        /// <summary>Not IsDeleted. Kept from before SDK 1.16, when this was the column.</summary>
        public bool IsActive { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        // SDK 1.17 (2026-11-09): the columns the table gained since.
        public Guid? GroupId { get; init; }
        public bool IsReport { get; init; }
        public bool IsBackground { get; init; }
    }

    public sealed class TemplateWorkflowStep
    {
        public Guid Id { get; init; }
        public Guid TemplateWorkflowId { get; init; }
        public string Name { get; init; } = string.Empty;
        public string StepType { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        [Obsolete("Steps have no time limit since SDK 1.13 (2026-10-07); always null. See TimerMinutes.")]
        public int? DueHours { get; init; }
        public DateTime CreatedAt { get; init; }
        /// <summary>The step's timer (SDK 1.13): after this many minutes of waiting, TimerActionId is taken by itself.</summary>
        public int? TimerMinutes { get; init; }
        public Guid? TimerActionId { get; init; }
        // SDK 1.17 (2026-11-09): the columns the table gained since.
        public Guid? AssignmentId { get; init; }
        public Guid? WatchAssignmentId { get; init; }
        public DateTime? UpdatedAt { get; init; }
        /// <summary>What the timer counts (2026-11-15): "Clock", or "WorkingTime" - the business calendar's working time only.</summary>
        public string TimerCounts { get; init; } = string.Empty;
        /// <summary>The action the step takes by itself once its sub-processes have all finished (2026-11-15); null: a person acts.</summary>
        public Guid? SubProcessesDoneActionId { get; init; }
    }

    public sealed class TemplateWorkflowStepAction
    {
        public Guid Id { get; init; }
        public Guid TemplateWorkflowStepId { get; init; }
        public string ActionName { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        public bool HideOnFirstVisit { get; init; }
        public bool HideOnRevisit { get; init; }
        public DateTime CreatedAt { get; init; }
        // SDK 1.17 (2026-11-09): the columns the table gained since.
        public DateTime? UpdatedAt { get; init; }
    }

    public sealed class TemplateWorkflowStepAssignee
    {
        public Guid Id { get; init; }
        public Guid TemplateWorkflowStepId { get; init; }
        public string AssigneeType { get; init; } = string.Empty;
        public Guid? UserId { get; init; }
        public Guid? PositionId { get; init; }
        public Guid? DepartmentId { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    public sealed class TemplateWorkflowTransition
    {
        public Guid Id { get; init; }
        public Guid FromStepId { get; init; }
        public Guid ToStepId { get; init; }
        public Guid? TemplateWorkflowStepActionId { get; init; }
        public DateTime CreatedAt { get; init; }
        // SDK 1.17 (2026-11-09): the columns the table gained since.
        public DateTime? UpdatedAt { get; init; }
    }

    public sealed class TemplateWorkflowField
    {
        public Guid Id { get; init; }
        public Guid TemplateWorkflowId { get; init; }
        public Guid? ParentFieldId { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Label { get; init; } = string.Empty;
        public string DataType { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        /// <summary>Soft delete (SDK 1.16): the row was deleted and stays for what points to it.</summary>
        public bool IsDeleted { get; init; }
        /// <summary>Not IsDeleted. Kept from before SDK 1.16, when this was the column.</summary>
        public bool IsActive { get; init; }
        public DateTime CreatedAt { get; init; }
        // SDK 1.17 (2026-11-09): the columns the table gained since.
        public DateTime? UpdatedAt { get; init; }
    }

    public sealed class TemplateWorkflowStepField
    {
        public Guid TemplateWorkflowStepId { get; init; }
        public Guid TemplateWorkflowFieldId { get; init; }
        public string Mode { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
        // SDK 1.17 (2026-11-09): the columns the table gained since.
        public DateTime? UpdatedAt { get; init; }
    }

    // ---- Running processes ------------------------------------------------------------------------

    public sealed class WorkflowInstance
    {
        public Guid Id { get; init; }
        public Guid TemplateWorkflowId { get; init; }
        public Guid InitiatorUserId { get; init; }
        public string Status { get; init; } = string.Empty;
        /// <summary>The request's form values as stored (JSON, field GUID -> value); Context.FormOf gives them typed.</summary>
        public string? FormData { get; init; }
        public DateTime StartedAt { get; init; }
        public DateTime? CompletedAt { get; init; }
        /// <summary>The number people see and search for ("Process No.", SDK 1.14); the database gives it, from 1.</summary>
        public long RequestNumber { get; init; }
        // SDK 1.17 (2026-11-09): the columns the table gained since.
        public Guid? TemplateWorkflowVersionId { get; init; }
        public Guid? ParentWorkflowStepId { get; init; }
        public DateTime? UpdatedAt { get; init; }
        public Guid? ProjectTicketId { get; init; }
    }

    /// <summary>
    /// A file uploaded to the product (SDK 1.14, table Files): what it is and who uploaded it; its content is read only with a
    /// link a screen gives (FileRef). Point to one with [References(typeof(UploadedFile))].
    /// </summary>
    public sealed class UploadedFile
    {
        public Guid Id { get; init; }
        public long Size { get; init; }
        public string ContentType { get; init; } = string.Empty;
        public string FileName { get; init; } = string.Empty;
        /// <summary>Who uploaded it (a person's Id).</summary>
        public Guid ActorId { get; init; }
        public DateTime CreatedAt { get; init; }
        // SDK 1.17 (2026-11-09): the columns the table gained since.
        public byte[] Sha256 { get; init; } = [];
    }

    /// <summary>A step of a running process; waiting while WorkflowStepActionId is null.</summary>
    public sealed class WorkflowStep
    {
        public Guid Id { get; init; }
        public Guid WorkflowInstanceId { get; init; }
        public Guid TemplateWorkflowStepId { get; init; }
        public Guid? TemplateWorkflowTransitionId { get; init; }
        public Guid? WorkflowStepActionId { get; init; }
        [Obsolete("Steps have no comment since SDK 1.9 (2026-10-03); always null.")]
        public string? Comment { get; init; }
        [Obsolete("Steps have no due date since SDK 1.13 (2026-10-07); always null. See TemplateWorkflowStep.TimerMinutes.")]
        public DateTime? DueAt { get; init; }
        public DateTime CreatedAt { get; init; }
        /// <summary>The step's timer tried its action and could not (why), SDK 1.13; null otherwise.</summary>
        public string? TimerProblem { get; init; }
        // SDK 1.17 (2026-11-09): the columns the table gained since.
        public string? FieldValues { get; init; }
        public string? SearchText { get; init; }
        public Guid? DelegationAssignmentId { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>The action taken on a step: which one, by whom, when.</summary>
    public sealed class WorkflowStepAction
    {
        public Guid Id { get; init; }
        public Guid TemplateWorkflowStepActionId { get; init; }
        /// <summary>The person who took it; Guid.Empty when it was not a person (the step's timer, SDK 1.13).</summary>
        public Guid UserId { get; init; }
        public DateTime CreatedAt { get; init; }
        // SDK 1.17 (2026-11-09): the columns the table gained since.
        public Guid ActorId { get; init; }
    }

    // ---- People, lists and sign-in (SDK 1.17) ----------------------------------------------------

    /// <summary>A row of Actors (SDK 1.17).</summary>
    public sealed class Actor
    {
        public Guid Id { get; init; }
        public string ActorType { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of Assignments (SDK 1.17).</summary>
    public sealed class Assignment
    {
        public Guid Id { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of Assignees (SDK 1.17).</summary>
    public sealed class Assignee
    {
        public Guid Id { get; init; }
        public Guid AssignmentId { get; init; }
        public string AssigneeType { get; init; } = string.Empty;
        public Guid? UserId { get; init; }
        public Guid? PositionId { get; init; }
        public Guid? DepartmentId { get; init; }
        public bool IsExcluded { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of SignInEvents (SDK 1.17).</summary>
    public sealed class SignInEvent
    {
        public Guid Id { get; init; }
        public Guid? UserId { get; init; }
        public string? Email { get; init; }
        public string Kind { get; init; } = string.Empty;
        public string? Reason { get; init; }
        public string? IpAddress { get; init; }
        public string? UserAgent { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of UserDevices (SDK 1.17).</summary>
    public sealed class UserDevice
    {
        public Guid Id { get; init; }
        public Guid UserId { get; init; }
        public string Platform { get; init; } = string.Empty;
        public string? AppVersion { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of NotificationReads (SDK 1.17).</summary>
    public sealed class NotificationRead
    {
        public Guid UserId { get; init; }
        public DateTime ReadAt { get; init; }
    }

    /// <summary>A row of AuditLogs (SDK 1.17).</summary>
    public sealed class AuditLog
    {
        public Guid Id { get; init; }
        public Guid ActorId { get; init; }
        public DateTime CreatedAt { get; init; }
        public string TableName { get; init; } = string.Empty;
        public Guid RowId { get; init; }
        public string Operation { get; init; } = string.Empty;
        public string? Changes { get; init; }
    }

    /// <summary>A row of AssistantMachines (SDK 1.17).</summary>
    public sealed class AssistantMachine
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string? Model { get; init; }
        public bool IsOn { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    // ---- Company settings (SDK 1.18) -------------------------------------------------------------

    /// <summary>
    /// A row of CompanySettings (SDK 1.18, 2026-12-06): the company's one settings row - the language every screen shows ("en", "tr")
    /// and the code host the company uses ("GitHub", "GitLab", "AzureDevOps"; null: none). Its hooks' secret is not here.
    /// </summary>
    public sealed class CompanySetting
    {
        public Guid Id { get; init; }
        public string Language { get; init; } = string.Empty;
        public string? CodeHostKind { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    // ---- Business calendar (SDK 1.17) ------------------------------------------------------------

    /// <summary>A row of BusinessCalendars (SDK 1.17): the company's one calendar - the time zone its week and holidays are read in (an IANA id, "Europe/Istanbul").</summary>
    public sealed class BusinessCalendar
    {
        public Guid Id { get; init; }
        public string TimeZone { get; init; } = string.Empty;
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of BusinessCalendarHours (SDK 1.17): a range of the working week on the calendar's wall clock ("Monday", 09:00-18:00; an end of 00:00 is midnight). A day without one is not a working day.</summary>
    public sealed class BusinessCalendarHour
    {
        public Guid Id { get; init; }
        public string Weekday { get; init; } = string.Empty;
        public TimeOnly StartTime { get; init; }
        public TimeOnly EndTime { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of BusinessCalendarHolidays (SDK 1.17): FirstDay to LastDay are off; OffFrom - the first day is off only from then; EveryYear - the same dates every year from its own year on.</summary>
    public sealed class BusinessCalendarHoliday
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public DateOnly FirstDay { get; init; }
        public DateOnly LastDay { get; init; }
        public TimeOnly? OffFrom { get; init; }
        public bool EveryYear { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    // ---- Process design (SDK 1.17) ---------------------------------------------------------------

    /// <summary>A row of TemplateWorkflowGroups (SDK 1.17).</summary>
    public sealed class TemplateWorkflowGroup
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of TemplateWorkflowRelations (SDK 1.17).</summary>
    public sealed class TemplateWorkflowRelation
    {
        public Guid Id { get; init; }
        public Guid ParentTemplateWorkflowStepId { get; init; }
        public Guid ChildTemplateWorkflowId { get; init; }
        public DateTime CreatedAt { get; init; }
        /// <summary>The started process's start action (2026-11-15); null: its start's one action.</summary>
        public Guid? StartActionId { get; init; }
    }

    /// <summary>A row of TemplateWorkflowSchedules (SDK 1.17).</summary>
    public sealed class TemplateWorkflowSchedule
    {
        public Guid Id { get; init; }
        public Guid TemplateWorkflowStepActionId { get; init; }
        public Guid OnBehalfOfUserId { get; init; }
        public string Repeat { get; init; } = string.Empty;
        public DateTime StartsAt { get; init; }
        public string? Problem { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        /// <summary>A run on a day that is not a working day (2026-11-15): "Run" at its time anyway, "NextWorkday" at the same time on the next working day, "Skip".</summary>
        public string OnNonWorkingDay { get; init; } = string.Empty;
    }

    /// <summary>A row of TemplateWorkflowVersions (SDK 1.17).</summary>
    public sealed class TemplateWorkflowVersion
    {
        public Guid Id { get; init; }
        public Guid TemplateWorkflowId { get; init; }
        public int Number { get; init; }
        public string Content { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
        public bool IsActive { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    // ---- Work tracking (SDK 1.17) ----------------------------------------------------------------

    /// <summary>A row of Projects (SDK 1.17).</summary>
    public sealed class Project
    {
        public Guid Id { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public Guid LeadUserId { get; init; }
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        public string? Description { get; init; }
        public bool IsArchived { get; init; }
        public Guid? ProjectCategoryId { get; init; }
        public string? Tone { get; init; }
        public Guid? TicketSetupId { get; init; }
    }

    /// <summary>A row of ProjectBoardColumns (SDK 1.17).</summary>
    public sealed class ProjectBoardColumn
    {
        public Guid Id { get; init; }
        public Guid ProjectId { get; init; }
        public string Name { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        public int? WipLimit { get; init; }
    }

    /// <summary>A row of ProjectBoardColumnStatuses (SDK 1.17).</summary>
    public sealed class ProjectBoardColumnStatus
    {
        public Guid ProjectId { get; init; }
        public Guid TicketStatusId { get; init; }
        public Guid ProjectBoardColumnId { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of ProjectCategories (SDK 1.17).</summary>
    public sealed class ProjectCategory
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string? Description { get; init; }
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of ProjectComponents (SDK 1.17).</summary>
    public sealed class ProjectComponent
    {
        public Guid Id { get; init; }
        public Guid ProjectId { get; init; }
        public string Name { get; init; } = string.Empty;
        public string? Description { get; init; }
        public Guid? LeadUserId { get; init; }
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of ProjectFeatures (SDK 1.17).</summary>
    public sealed class ProjectFeature
    {
        public Guid ProjectId { get; init; }
        public string Feature { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of ProjectFilters (SDK 1.17).</summary>
    public sealed class ProjectFilter
    {
        public Guid Id { get; init; }
        public Guid ProjectId { get; init; }
        public Guid? UserId { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Query { get; init; } = string.Empty;
        public bool IsShared { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of ProjectFormerCodes (SDK 1.17).</summary>
    public sealed class ProjectFormerCode
    {
        public string Code { get; init; } = string.Empty;
        public Guid ProjectId { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of ProjectLabels (SDK 1.17).</summary>
    public sealed class ProjectLabel
    {
        public Guid Id { get; init; }
        public Guid ProjectId { get; init; }
        public string Name { get; init; } = string.Empty;
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of ProjectSprints (SDK 1.17).</summary>
    public sealed class ProjectSprint
    {
        public Guid Id { get; init; }
        public Guid ProjectId { get; init; }
        public string Name { get; init; } = string.Empty;
        public string? Goal { get; init; }
        public DateTime? EndDate { get; init; }
        public DateTime? StartedAt { get; init; }
        public DateTime? CompletedAt { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of ProjectTemplates (SDK 1.17).</summary>
    public sealed class ProjectTemplate
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string? Description { get; init; }
        public string Family { get; init; } = string.Empty;
        public Guid TicketWorkflowId { get; init; }
        public int SortOrder { get; init; }
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of ProjectTemplateFeatures (SDK 1.17).</summary>
    public sealed class ProjectTemplateFeature
    {
        public Guid ProjectTemplateId { get; init; }
        public string Feature { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of ProjectTemplateTypes (SDK 1.17).</summary>
    public sealed class ProjectTemplateType
    {
        public Guid ProjectTemplateId { get; init; }
        public Guid TicketTypeId { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of ProjectTickets (SDK 1.17).</summary>
    public sealed class ProjectTicket
    {
        public Guid Id { get; init; }
        public Guid ProjectId { get; init; }
        public int Number { get; init; }
        public Guid TicketTypeId { get; init; }
        public Guid? TicketPriorityId { get; init; }
        public Guid TicketStatusId { get; init; }
        public string Title { get; init; } = string.Empty;
        public string? Description { get; init; }
        public Guid? ParentTicketId { get; init; }
        public DateTime? DueDate { get; init; }
        public Guid ReporterUserId { get; init; }
        public Guid? OwnerUserId { get; init; }
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        public Guid? ProjectSprintId { get; init; }
        public long? BacklogRank { get; init; }
        public decimal? StoryPoints { get; init; }
        public int? EstimateMinutes { get; init; }
        public Guid? WatchAssignmentId { get; init; }
        public string? SearchText { get; init; }
        public string? Environment { get; init; }
        public bool IsFlagged { get; init; }
        public int? RemainingMinutes { get; init; }
        public DateTime? StartDate { get; init; }
        public Guid? TicketResolutionId { get; init; }
    }

    /// <summary>A row of ProjectTicketChanges (SDK 1.17).</summary>
    public sealed class ProjectTicketChange
    {
        public Guid Id { get; init; }
        public Guid ProjectTicketId { get; init; }
        public int Number { get; init; }
        public Guid ActorId { get; init; }
        public DateTime CreatedAt { get; init; }
        public Guid? OldStatusId { get; init; }
    }

    /// <summary>A row of ProjectTicketChangeItems (SDK 1.17).</summary>
    public sealed class ProjectTicketChangeItem
    {
        public Guid ProjectTicketChangeId { get; init; }
        public string Field { get; init; } = string.Empty;
        public string? OldValue { get; init; }
    }

    /// <summary>A row of ProjectTicketComments (SDK 1.17).</summary>
    public sealed class ProjectTicketComment
    {
        public Guid Id { get; init; }
        public Guid ProjectTicketId { get; init; }
        public Guid ActorId { get; init; }
        public string Body { get; init; } = string.Empty;
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        public string? SearchText { get; init; }
    }

    /// <summary>A row of ProjectTicketCommentReactions (SDK 1.17).</summary>
    public sealed class ProjectTicketCommentReaction
    {
        public Guid ProjectTicketCommentId { get; init; }
        public Guid UserId { get; init; }
        public string Emoji { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of ProjectTicketComponents (SDK 1.17).</summary>
    public sealed class ProjectTicketComponent
    {
        public Guid ProjectTicketId { get; init; }
        public Guid ProjectComponentId { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of ProjectTicketFieldValues (SDK 1.17).</summary>
    public sealed class ProjectTicketFieldValue
    {
        public Guid ProjectTicketId { get; init; }
        public Guid TicketFieldId { get; init; }
        public string? TextValue { get; init; }
        public decimal? NumberValue { get; init; }
        public DateTime? DateValue { get; init; }
        public bool? BoolValue { get; init; }
        public Guid? TicketFieldOptionId { get; init; }
        public Guid? UserId { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of ProjectTicketFiles (SDK 1.17).</summary>
    public sealed class ProjectTicketFile
    {
        public Guid FileId { get; init; }
        public Guid ProjectTicketId { get; init; }
    }

    /// <summary>A row of ProjectTicketFormerKeys (SDK 1.17).</summary>
    public sealed class ProjectTicketFormerKey
    {
        public Guid ProjectId { get; init; }
        public int Number { get; init; }
        public Guid ProjectTicketId { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of ProjectTicketLabels (SDK 1.17).</summary>
    public sealed class ProjectTicketLabel
    {
        public Guid ProjectTicketId { get; init; }
        public Guid ProjectLabelId { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of ProjectTicketLinks (SDK 1.17).</summary>
    public sealed class ProjectTicketLink
    {
        public Guid Id { get; init; }
        public Guid SourceTicketId { get; init; }
        public Guid TargetTicketId { get; init; }
        public Guid TicketLinkTypeId { get; init; }
        public Guid ActorId { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of ProjectTicketMentions (SDK 1.17).</summary>
    public sealed class ProjectTicketMention
    {
        public Guid Id { get; init; }
        public Guid ProjectTicketId { get; init; }
        public Guid? ProjectTicketCommentId { get; init; }
        public Guid? ProjectTicketChangeId { get; init; }
        public Guid UserId { get; init; }
    }

    /// <summary>A row of ProjectTicketVersions (SDK 1.17).</summary>
    public sealed class ProjectTicketVersion
    {
        public Guid ProjectTicketId { get; init; }
        public Guid ProjectVersionId { get; init; }
        public string Kind { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of ProjectTicketVotes (SDK 1.17).</summary>
    public sealed class ProjectTicketVote
    {
        public Guid ProjectTicketId { get; init; }
        public Guid UserId { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of ProjectTicketWebLinks (SDK 1.17).</summary>
    public sealed class ProjectTicketWebLink
    {
        public Guid Id { get; init; }
        public Guid ProjectTicketId { get; init; }
        public string Url { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public Guid ActorId { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>A row of ProjectTicketWorklogs (SDK 1.17).</summary>
    public sealed class ProjectTicketWorklog
    {
        public Guid Id { get; init; }
        public Guid ProjectTicketId { get; init; }
        public Guid UserId { get; init; }
        public DateTime StartedAt { get; init; }
        public int Minutes { get; init; }
        public string? Note { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of ProjectVersions (SDK 1.17).</summary>
    public sealed class ProjectVersion
    {
        public Guid Id { get; init; }
        public Guid ProjectId { get; init; }
        public string Name { get; init; } = string.Empty;
        public string? Description { get; init; }
        public DateTime? StartDate { get; init; }
        public DateTime? ReleaseDate { get; init; }
        public bool IsReleased { get; init; }
        public bool IsArchived { get; init; }
        public int SortOrder { get; init; }
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of TicketFields (SDK 1.17).</summary>
    public sealed class TicketField
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string DataType { get; init; } = string.Empty;
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        public Guid? ProjectId { get; init; }
    }

    /// <summary>A row of TicketFieldOptions (SDK 1.17).</summary>
    public sealed class TicketFieldOption
    {
        public Guid Id { get; init; }
        public Guid TicketFieldId { get; init; }
        public string Name { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of TicketLinkTypes (SDK 1.17).</summary>
    public sealed class TicketLinkType
    {
        public Guid Id { get; init; }
        public string OutwardName { get; init; } = string.Empty;
        public string InwardName { get; init; } = string.Empty;
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of TicketPriorities (SDK 1.17).</summary>
    public sealed class TicketPriority
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of TicketResolutions (SDK 1.17).</summary>
    public sealed class TicketResolution
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string? Description { get; init; }
        public int SortOrder { get; init; }
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of TicketSetups (SDK 1.17).</summary>
    public sealed class TicketSetup
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string? Description { get; init; }
        public Guid? ProjectId { get; init; }
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of TicketSetupFields (SDK 1.17).</summary>
    public sealed class TicketSetupField
    {
        public Guid TicketSetupId { get; init; }
        public Guid TicketTypeId { get; init; }
        public Guid TicketFieldId { get; init; }
        public bool IsRequired { get; init; }
        public int SortOrder { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A row of TicketSetupTypes (SDK 1.17).</summary>
    public sealed class TicketSetupType
    {
        public Guid TicketSetupId { get; init; }
        public Guid TicketTypeId { get; init; }
        public Guid TicketWorkflowId { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>
    /// A row of TicketStatuses (SDK 1.17): Category "ToDo", "InProgress" or "Done" (closing); IsPassive (SDK 1.18): no ticket moves
    /// into it any more; NotifyAssignmentId (SDK 1.18): who hears a ticket moved into it (an Assignments list; null: none of its own).
    /// </summary>
    public sealed class TicketStatus
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Category { get; init; } = string.Empty;
        public bool IsDeleted { get; init; }
        public bool IsPassive { get; init; }
        public Guid? NotifyAssignmentId { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        public Guid? ProjectId { get; init; }
    }

    /// <summary>A row of TicketTypes (SDK 1.17).</summary>
    public sealed class TicketType
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Kind { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        public Guid? ProjectId { get; init; }
    }

    /// <summary>A row of TicketWorkflows (SDK 1.17).</summary>
    public sealed class TicketWorkflow
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public Guid InitialStatusId { get; init; }
        public bool IsDeleted { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        public Guid? ProjectId { get; init; }
    }

    /// <summary>A row of TicketWorkflowTransitions (SDK 1.17).</summary>
    public sealed class TicketWorkflowTransition
    {
        public Guid Id { get; init; }
        public Guid TicketWorkflowId { get; init; }
        public string Name { get; init; } = string.Empty;
        public Guid? FromStatusId { get; init; }
        public Guid ToStatusId { get; init; }
        /// <summary>Who may take the move (Assignment; null: whoever may move tickets in the project).</summary>
        public Guid? AssignmentId { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>Where a status's box sits in its workflow's drawing (one the owner placed; the others are placed by themselves).</summary>
    public sealed class TicketWorkflowPlace
    {
        public Guid Id { get; init; }
        public Guid TicketWorkflowId { get; init; }
        public Guid TicketStatusId { get; init; }
        public int X { get; init; }
        public int Y { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>
    /// A row of CodeItems (SDK 1.18, 2026-12-10): a commit, branch or pull / merge request the code host told of - Kind "Commit",
    /// "Branch" or "Request"; Ref its id, name or number in the repository; State a request's "Open", "Merged" or "Closed".
    /// </summary>
    public sealed class CodeItem
    {
        public Guid Id { get; init; }
        public string Kind { get; init; } = string.Empty;
        public string Repository { get; init; } = string.Empty;
        public string Ref { get; init; } = string.Empty;
        public string? Title { get; init; }
        public string Url { get; init; } = string.Empty;
        public string? Author { get; init; }
        public string? State { get; init; }
        public string? SourceBranch { get; init; }
        public string? TargetBranch { get; init; }
        public DateTime At { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }

    /// <summary>A ticket a commit, branch or request names by its key (SDK 1.18, 2026-12-10).</summary>
    public sealed class ProjectTicketCodeItem
    {
        public Guid ProjectTicketId { get; init; }
        public Guid CodeItemId { get; init; }
        public DateTime CreatedAt { get; init; }
    }
}
