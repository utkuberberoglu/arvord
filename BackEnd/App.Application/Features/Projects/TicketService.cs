using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Chat;
using App.Application.Features.Files;
using App.Application.Features.Notifications;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Globalization;
using System.Net;
using PersonOptionDto = App.Application.Features.Designer.PersonOptionDto;

namespace App.Application.Features.Projects
{
    /// <summary>A move the ticket may make from where it is: what the button says and where it leads.</summary>
    public record TicketMoveDto
    {
        public Guid TransitionId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string ToStatus { get; set; } = string.Empty;
        public string ToCategory { get; set; } = string.Empty;
    }

    /// <summary>A ticket under this one.</summary>
    public record TicketChildDto
    {
        public Guid Id { get; set; }
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public Guid? OwnerId { get; set; }
        public string? OwnerName { get; set; }
    }

    /// <summary>A ticket to choose (as a parent).</summary>
    public record TicketRefDto
    {
        public Guid Id { get; set; }
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
    }

    /// <summary>An attachment; Url is a link that opens it for a while.</summary>
    public record TicketFileDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        /// <summary>An image is shown on the ticket; any other file is downloaded.</summary>
        public bool IsImage { get; set; }
        /// <summary>In bytes.</summary>
        public long Size { get; set; }
        /// <summary>Whether the caller may remove it: their own upload ("Delete own attachments") or anyone's ("Delete all attachments").</summary>
        public bool CanRemove { get; set; }
    }

    /// <summary>A comment; its text holds a mention as &lt;@person's Id&gt; (TicketDto.Mentions has the names).</summary>
    public record TicketCommentDto
    {
        public Guid Id { get; set; }
        /// <summary>Who wrote it (their avatar, with their picture).</summary>
        public Guid AuthorId { get; set; }
        public string AuthorName { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        /// <summary>Set when it was edited.</summary>
        public DateTime? UpdatedAt { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
        /// <summary>Its reactions, each emoji once, in the order they came.</summary>
        public List<TicketReactionDto> Reactions { get; set; } = new();
    }

    /// <summary>A comment's reaction: the emoji, how many gave it, whether the caller did, who.</summary>
    public record TicketReactionDto
    {
        public string Emoji { get; set; } = string.Empty;
        public int Count { get; set; }
        public bool Mine { get; set; }
        public List<string> Names { get; set; } = new();
    }

    /// <summary>A version of the project, as a ticket shows or offers it.</summary>
    public record TicketVersionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsReleased { get; set; }
        public bool IsArchived { get; set; }
    }

    /// <summary>A link from the ticket to a page anywhere.</summary>
    public record TicketWebLinkDto
    {
        public Guid Id { get; set; }
        public string Url { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
    }

    /// <summary>A field a change replaced, by the name people know it; From and To are null when the text is not shown (the description).</summary>
    public record TicketHistoryItemDto
    {
        public string Field { get; set; } = string.Empty;
        public string? From { get; set; }
        public string? To { get; set; }
        /// <summary>The values are long text: the screen says only that it changed.</summary>
        public bool TextOnly { get; set; }
    }

    /// <summary>One save in the ticket's history (the newest first); Opened: the entry of the ticket being opened.</summary>
    public record TicketHistoryDto
    {
        public DateTime At { get; set; }
        public string Who { get; set; } = string.Empty;
        public bool Opened { get; set; }
        public List<TicketHistoryItemDto> Items { get; set; } = new();
    }

    /// <summary>A link of the ticket to another, read from this side ("blocks ERP-15", "is blocked by ERP-9").</summary>
    public record TicketLinkDto
    {
        public Guid Id { get; set; }
        public string Phrase { get; set; } = string.Empty;
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
    }

    /// <summary>A link type to choose: how it reads from each side.</summary>
    public record TicketLinkTypeOptionDto
    {
        public Guid Id { get; set; }
        public string Outward { get; set; } = string.Empty;
        public string Inward { get; set; } = string.Empty;
    }

    /// <summary>Time logged on the ticket.</summary>
    public record TicketWorklogDto
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }
        public string UserName { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public int Minutes { get; set; }
        /// <summary>"1h 30m".</summary>
        public string Duration { get; set; } = string.Empty;
        public string? Note { get; set; }
        public bool CanRemove { get; set; }
    }

    /// <summary>A custom field on the ticket's type: its value as the screen edits it (Value) and shows it (Shown).</summary>
    public record TicketFieldDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>Text, Number, Date, Bool, Option or User.</summary>
        public string Type { get; set; } = string.Empty;
        public bool Required { get; set; }
        /// <summary>The text, a number, a day (yyyy-MM-dd), true/false, an option's or person's Id; null: none.</summary>
        public string? Value { get; set; }
        public string? Shown { get; set; }
        /// <summary>An Option field's choices.</summary>
        public List<TicketOptionDto> Options { get; set; } = new();
    }

    /// <summary>A process started from the ticket.</summary>
    public record TicketProcessDto
    {
        public Guid InstanceId { get; set; }
        public long Number { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }

    /// <summary>The Ticket screen: everything it shows and, for someone who may work, what they may choose.</summary>
    public record TicketDto
    {
        public Guid Id { get; set; }
        public string Key { get; set; } = string.Empty;
        public ProjectHeaderDto Project { get; set; } = new();
        public string Title { get; set; } = string.Empty;
        /// <summary>The text; a mention is in it as &lt;@person's Id&gt; (Mentions has the names).</summary>
        public string? Description { get; set; }
        public string Type { get; set; } = string.Empty;
        /// <summary>Epic, Standard or SubTask.</summary>
        public string Kind { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        /// <summary>The moves from the present status (none for someone who cannot work in the project).</summary>
        public List<TicketMoveDto> Moves { get; set; } = new();
        public Guid? PriorityId { get; set; }
        public string? Priority { get; set; }
        public Guid? OwnerId { get; set; }
        public string? OwnerName { get; set; }
        public Guid ReporterId { get; set; }
        public string ReporterName { get; set; } = string.Empty;
        public Guid? ParentId { get; set; }
        public string? ParentKey { get; set; }
        public string? ParentTitle { get; set; }
        /// <summary>The due day (yyyy-MM-dd), or null.</summary>
        public string? DueDate { get; set; }
        /// <summary>Whether it is planned itself: a standard ticket has a sprint and story points (a sub-task follows its parent, an epic has neither).</summary>
        public bool IsPlanned { get; set; }
        /// <summary>The sprint it is in (a sub-task: its parent's); null: none (the backlog).</summary>
        public Guid? SprintId { get; set; }
        public string? Sprint { get; set; }
        public decimal? StoryPoints { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        /// <summary>What may be chosen when editing; empty for someone who cannot work in the project.</summary>
        public List<TicketOptionDto> Priorities { get; set; } = new();
        public List<PersonOptionDto> People { get; set; } = new();
        /// <summary>The sprints it may be put in (the running one first) - and the closed one it is in, to show it.</summary>
        public List<SprintOptionDto> Sprints { get; set; } = new();
        /// <summary>The tickets that may be its parent (none for an epic).</summary>
        public List<TicketRefDto> Parents { get; set; } = new();
        /// <summary>Whether a ticket of this kind has a parent at all (an epic has none).</summary>
        public bool CanHaveParent { get; set; }
        /// <summary>Whether it must have one (a sub-task).</summary>
        public bool NeedsParent { get; set; }

        public List<TicketChildDto> Children { get; set; } = new();
        public int DoneChildren { get; set; }
        /// <summary>The types a child of this ticket may be (none: it cannot have children).</summary>
        public List<TicketTypeOptionDto> ChildTypes { get; set; } = new();
        public List<TicketFileDto> Files { get; set; } = new();
        public List<TicketCommentDto> Comments { get; set; } = new();
        public List<TicketHistoryDto> History { get; set; } = new();
        /// <summary>The people the description and the comments mention, with their current names.</summary>
        public List<PersonOptionDto> Mentions { get; set; } = new();
        /// <summary>Who may be mentioned (the people who can see the project); empty for someone who cannot work in it.</summary>
        public List<PersonOptionDto> Mentionable { get; set; } = new();

        public Guid TypeId { get; set; }
        /// <summary>The types it may change to: the same kind, used by the project (empty for someone who cannot work in it).</summary>
        public List<TicketTypeOptionDto> TypeOptions { get; set; } = new();
        public List<string> Labels { get; set; } = new();
        /// <summary>The project's labels (to choose from; a new name makes one).</summary>
        public List<string> LabelOptions { get; set; } = new();
        public List<TicketLinkDto> Links { get; set; } = new();
        public List<TicketLinkTypeOptionDto> LinkTypes { get; set; } = new();
        public List<PersonOptionDto> Watchers { get; set; } = new();
        /// <summary>The caller watches it.</summary>
        public bool Watching { get; set; }
        public int? EstimateMinutes { get; set; }
        /// <summary>"2h 30m"; null: no estimate.</summary>
        public string? Estimate { get; set; }
        public int SpentMinutes { get; set; }
        public string? Spent { get; set; }
        /// <summary>The estimate less the time logged (never below none); null: no estimate.</summary>
        public string? Remaining { get; set; }
        public List<TicketWorklogDto> Worklogs { get; set; } = new();
        public List<TicketFieldDto> Fields { get; set; } = new();
        public List<TicketProcessDto> Processes { get; set; } = new();
        /// <summary>The commits, branches and pull / merge requests that name it (the code host's; null: none).</summary>
        public App.Application.Features.CodeHosts.TicketDevelopmentDto? Development { get; set; }
        /// <summary>The processes the caller may start from it.</summary>
        public List<TicketOptionDto> Startable { get; set; } = new();

        /// <summary>How it ended (null: not done); ResolvedAt: when it got it (derived from its history).</summary>
        public Guid? ResolutionId { get; set; }
        public string? Resolution { get; set; }
        public DateTime? ResolvedAt { get; set; }
        /// <summary>The company's resolutions (for someone who may work, on a done ticket).</summary>
        public List<TicketOptionDto> Resolutions { get; set; } = new();
        /// <summary>The start day (yyyy-MM-dd), or null.</summary>
        public string? StartDate { get; set; }
        public bool IsFlagged { get; set; }
        /// <summary>The time remaining as a person set it (null: the estimate less the time logged - Remaining says it).</summary>
        public int? RemainingMinutes { get; set; }
        /// <summary>Where it happens: rich text like the description.</summary>
        public string? Environment { get; set; }
        public List<TicketVersionDto> FixVersions { get; set; } = new();
        public List<TicketVersionDto> AffectsVersions { get; set; } = new();
        /// <summary>The project's versions a ticket may be put in (not archived); empty for someone who cannot work in it.</summary>
        public List<TicketVersionDto> VersionOptions { get; set; } = new();
        public List<TicketOptionDto> Components { get; set; } = new();
        public List<TicketOptionDto> ComponentOptions { get; set; } = new();
        public int Votes { get; set; }
        public bool Voted { get; set; }
        public List<TicketWebLinkDto> WebLinks { get; set; } = new();
        /// <summary>The reactions offered under a comment (the chat's palette).</summary>
        public List<string> ReactionChoices { get; set; } = new();
    }

    /// <summary>A status a moving ticket may take in the other project.</summary>
    public record MoveTargetStatusDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
    }

    /// <summary>A type of the other project a moving ticket may become (its kind), with the statuses of its workflow there.</summary>
    public record MoveTargetTypeDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<MoveTargetStatusDto> Statuses { get; set; } = new();
    }

    public record MoveTargetDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public List<MoveTargetTypeDto> Types { get; set; } = new();
    }

    /// <summary>
    /// What moving a ticket to another project asks: the projects the caller may create tickets in (each with the types of
    /// the ticket's kind it uses and their statuses); Problem: why this ticket cannot move (null: it can).
    /// </summary>
    public record TicketMoveFormDto
    {
        public string Key { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        /// <summary>Its sub-tasks, which move with it.</summary>
        public int SubTasks { get; set; }
        public List<MoveTargetDto> Projects { get; set; } = new();
        public string? Problem { get; set; }
    }

    /// <summary>Where a ticket moves: the project (its code), the type it becomes there and its status there.</summary>
    public record MoveTicketRequest(string? ProjectCode, Guid? TypeId, Guid? StatusId);

    /// <summary>A ticket's versions of one kind (Fix: shipped in; Affects: found in), as a whole list.</summary>
    public record SetTicketVersionsRequest(string? Kind, List<Guid>? Ids);
    /// <summary>A ticket's components, as a whole list.</summary>
    public record SetTicketIdsRequest(List<Guid>? Ids);
    public record VoteRequest(bool Vote);

    public record SetLabelsRequest(List<string>? Names);
    /// <summary>Outward: the ticket is the side that reads OutwardName ("ERP-12 blocks the other").</summary>
    public record AddLinkRequest(Guid? TypeId, string? OtherKey, bool Outward);
    public record SetWatchersRequest(List<Guid>? People);

    /// <summary>One field of a ticket (TicketFields): an Id, a day (yyyy-MM-dd) or the text itself; null clears it.</summary>
    public record SetTicketFieldRequest(string? Field, string? Value);
    public record SaveCommentRequest(string? Body);
    /// <summary>Files uploaded before (POST api/Files), to attach.</summary>
    public record AddTicketFilesRequest(List<Guid>? FileIds);

    public record TicketDeletedDto
    {
        public string ProjectCode { get; set; } = string.Empty;
    }

    /// <summary>A required custom field of a type, asked when a ticket of it is created.</summary>
    public record TicketFormFieldDto
    {
        public Guid TypeId { get; set; }
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public List<TicketOptionDto> Options { get; set; } = new();
    }

    /// <summary>What the "Create ticket" window offers in a project.</summary>
    public record TicketFormDto
    {
        public ProjectHeaderDto Project { get; set; } = new();
        public List<TicketTypeOptionDto> Types { get; set; } = new();
        public List<TicketOptionDto> Priorities { get; set; } = new();
        public List<PersonOptionDto> People { get; set; } = new();
        /// <summary>The parents a standard ticket may have.</summary>
        public List<TicketRefDto> Epics { get; set; } = new();
        /// <summary>The parents a sub-task may have: unfinished standard tickets.</summary>
        public List<TicketRefDto> Tickets { get; set; } = new();
        /// <summary>The sprints a new standard ticket may be put in (the running one first); none chosen: the backlog.</summary>
        public List<SprintOptionDto> Sprints { get; set; } = new();
        /// <summary>The required custom fields, by type.</summary>
        public List<TicketFormFieldDto> Fields { get; set; } = new();
    }

    /// <summary>SprintId: for a standard ticket only (null: the backlog). Fields: custom values by field Id (as TicketFieldDto.Value).</summary>
    public record CreateTicketRequest(Guid TypeId, string? Title, string? Description, Guid? PriorityId, Guid? OwnerId, Guid? ParentId, Guid? SprintId,
        Dictionary<Guid, string?>? Fields = null);

    public record TicketCreatedDto
    {
        public Guid Id { get; set; }
        public string Key { get; set; } = string.Empty;
    }

    /// <summary>
    /// The Ticket screen and the "Create ticket" window (work tracking). Who may see and do what is ProjectAccess's;
    /// every write of the ticket itself goes through TicketBook (which records the history); comments and attachments
    /// are the ticket's own rows and are written here. Each write answers with the ticket as it is afterwards.
    /// </summary>
    public interface ITicketService
    {
        Task<ServiceResult<TicketDto>> GetAsync(string? key);
        Task<ServiceResult<TicketDto>> SetAsync(string? key, SetTicketFieldRequest request);
        Task<ServiceResult<TicketDto>> MoveAsync(string? key, Guid transitionId);
        Task<ServiceResult<TicketDto>> AddCommentAsync(string? key, SaveCommentRequest request);
        Task<ServiceResult<TicketDto>> EditCommentAsync(Guid commentId, SaveCommentRequest request);
        Task<ServiceResult<TicketDto>> DeleteCommentAsync(Guid commentId);
        Task<ServiceResult<TicketDto>> AddFilesAsync(string? key, AddTicketFilesRequest request);
        Task<ServiceResult<TicketDto>> RemoveFileAsync(string? key, Guid fileId);
        Task<ServiceResult<TicketDeletedDto>> DeleteAsync(string? key);
        Task<ServiceResult<TicketFormDto>> GetFormAsync(string? code);
        Task<ServiceResult<TicketCreatedDto>> CreateAsync(string? code, CreateTicketRequest request);
        Task<ServiceResult<TicketDto>> SetLabelsAsync(string? key, SetLabelsRequest request);
        Task<ServiceResult<TicketDto>> AddLinkAsync(string? key, AddLinkRequest request);
        Task<ServiceResult<TicketDto>> RemoveLinkAsync(string? key, Guid linkId);
        Task<ServiceResult<TicketDto>> SetWatchersAsync(string? key, SetWatchersRequest request);
        Task<ServiceResult<TicketDto>> LogWorkAsync(string? key, LogWorkRequest request);
        Task<ServiceResult<TicketDto>> RemoveWorklogAsync(string? key, Guid worklogId);
        Task<ServiceResult<TicketCreatedDto>> CopyAsync(string? key);
        Task<ServiceResult<TicketDto>> SetVersionsAsync(string? key, SetTicketVersionsRequest request);
        Task<ServiceResult<TicketDto>> SetComponentsAsync(string? key, SetTicketIdsRequest request);
        Task<ServiceResult<TicketDto>> VoteAsync(string? key, VoteRequest request);
        Task<ServiceResult<TicketDto>> AddWebLinkAsync(string? key, AddWebLinkRequest request);
        Task<ServiceResult<TicketDto>> RemoveWebLinkAsync(string? key, Guid linkId);
        Task<ServiceResult<TicketDto>> ReactAsync(Guid commentId, ReactRequest request);
        Task<ServiceResult<TicketMoveFormDto>> GetMoveFormAsync(string? key);
        /// <summary>Moves the ticket to another project; the answer is the ticket there (its new key).</summary>
        Task<ServiceResult<TicketDto>> MoveToProjectAsync(string? key, MoveTicketRequest request);
    }

    public sealed class TicketService(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        ITicketBook ticketBook,
        IFileLinks fileLinks,
        IUserRepository userRepository,
        IGenericRepository<Project> projectRepository,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<TicketSetupType> projectTypeRepository,
        IProjectSetup setups,
        IGenericRepository<ProjectSprint> sprintRepository,
        IGenericRepository<ProjectTicketComment> commentRepository,
        IGenericRepository<ProjectTicketFile> fileRepository,
        IGenericRepository<ProjectTicketChange> changeRepository,
        IGenericRepository<UploadedFile> uploadRepository,
        IGenericRepository<TicketType> typeRepository,
        IGenericRepository<TicketPriority> priorityRepository,
        IGenericRepository<TicketStatus> statusRepository,
        IGenericRepository<TicketWorkflowTransition> transitionRepository,
        IGenericRepository<TicketWorkflow> workflowRepository,
        IGenericRepository<ProjectTicketLabel> ticketLabelRepository,
        IGenericRepository<ProjectLabel> labelRepository,
        IGenericRepository<ProjectTicketLink> linkRepository,
        IGenericRepository<TicketLinkType> linkTypeRepository,
        IGenericRepository<ProjectTicketWorklog> worklogRepository,
        IGenericRepository<TicketSetupField> typeFieldRepository,
        IGenericRepository<TicketField> fieldRepository,
        IGenericRepository<TicketFieldOption> optionRepository,
        IGenericRepository<ProjectTicketFieldValue> valueRepository,
        IGenericRepository<WorkflowInstance> instanceRepository,
        IGenericRepository<TemplateWorkflow> templateRepository,
        IGenericRepository<TicketResolution> resolutionRepository,
        IGenericRepository<ProjectVersion> versionRepository,
        IGenericRepository<ProjectTicketVersion> ticketVersionRepository,
        IGenericRepository<ProjectComponent> componentRepository,
        IGenericRepository<ProjectTicketComponent> ticketComponentRepository,
        IGenericRepository<ProjectTicketVote> voteRepository,
        IGenericRepository<ProjectTicketWebLink> webLinkRepository,
        IGenericRepository<ProjectTicketCommentReaction> reactionRepository,
        IAssignmentRepository assignmentRepository,
        App.Application.Features.Assignments.IStartAccess startAccess,
        ITicketParts parts,
        ITicketMentions mentions,
        ITicketNotices notices,
        ITicketSearchText searchText,
        ITicketNews news,
        IUnitOfWork unitOfWork,
        ITicketMoveRights moveRights,
        App.Application.Features.CodeHosts.ICodeDevelopment development) : ITicketService
    {
        private static string ChooseWho => Text.Of("common.signIn");
        private static string CannotSee => Text.Of("common.cannotSeeProject");
        private static string CannotWork => Text.Of("tickets.cannotChange");

        // The caller in a project, with what they may do there; Ticket: the ticket the request is about.
        private sealed record Scene(User User, Project Project, ProjectRights Rights, Grants Grants, Guid Ticket);

        public async Task<ServiceResult<TicketDto>> GetAsync(string? key)
        {
            var (scene, problem) = await OpenAsync<TicketDto>(key, work: false);
            return problem ?? ServiceResult<TicketDto>.Success(await BuildAsync(scene!));
        }

        public async Task<ServiceResult<TicketDto>> SetAsync(string? key, SetTicketFieldRequest request)
        {
            var (scene, problem) = await OpenAsync<TicketDto>(key, work: false);
            if (problem is not null)
                return problem;
            var needs = TicketPermissions.ForField(request.Field);
            if (Needs<TicketDto>(scene!, needs) is { } refused)
                return refused;
            var before = Told(scene!.Ticket);
            if (await ticketBook.SetAsync(scene.Project, scene.Ticket, request.Field, request.Value, scene.User) is { } notDone)
                return ServiceResult<TicketDto>.Fail(notDone.Message, notDone.Status);
            var after = Told(scene.Ticket);
            // Given to someone new, or someone new mentioned in the description: they hear it.
            if (after.Owner is not null && after.Owner != before.Owner)
                await notices.AssignedAsync(scene.Ticket, scene.User);
            var mentioned = RichText.MentionsOf(after.Description).Except(RichText.MentionsOf(before.Description)).ToList();
            if (mentioned.Count > 0)
                await notices.MentionedAsync(scene.Ticket, mentioned, scene.User);
            return ServiceResult<TicketDto>.Success(await BuildAsync(scene));
        }

        // What a change of the ticket may tell people about: who has it, and its description.
        private (Guid? Owner, string? Description) Told(Guid ticketId) =>
            ticketRepository.Where(t => t.Id == ticketId).Select(t => new { t.Owneruserid, t.Description }).ToList()
                .Select(t => (t.Owneruserid, t.Description)).First();

        public async Task<ServiceResult<TicketDto>> MoveAsync(string? key, Guid transitionId)
        {
            var (scene, problem) = await OpenAsync<TicketDto>(key, work: false);
            if (problem is not null)
                return problem;
            if (Needs<TicketDto>(scene!, TicketPermissions.Transition) is { } refused)
                return refused;
            return await ticketBook.MoveAsync(scene!.Project, scene.Ticket, transitionId, null, null, scene.User) is { } notDone
                ? ServiceResult<TicketDto>.Fail(notDone.Message, notDone.Status)
                : ServiceResult<TicketDto>.Success(await BuildAsync(scene));
        }

        // ---- Comments ------------------------------------------------------------------------

        public async Task<ServiceResult<TicketDto>> AddCommentAsync(string? key, SaveCommentRequest request)
        {
            var (scene, problem) = await OpenAsync<TicketDto>(key, work: false);
            if (problem is not null)
                return problem;
            if (Needs<TicketDto>(scene!, TicketPermissions.CommentAdd) is { } refused)
                return refused;
            var (body, bodyProblem) = RichText.Normalize(request.Body, TicketImages.Of(fileRepository, scene!.Ticket));
            if (bodyProblem is not null)
                return ServiceResult<TicketDto>.Fail(bodyProblem);
            if (body is null)
                return ServiceResult<TicketDto>.Fail(Text.Of("tickets.writeCommentFirst"));
            var comment = new ProjectTicketComment
            {
                Id = Guid.NewGuid(),
                Projectticketid = scene!.Ticket,
                Actorid = scene.User.Id, // a person's actor has the person's Id
                Body = body,
                Searchtext = searchText.Of(body),
                Createdat = DateTime.UtcNow
            };
            await commentRepository.AddAsync(comment);
            var mentioned = await mentions.CommentAsync(scene.Ticket, comment.Id, body);
            await unitOfWork.SaveChangesAsync();
            await news.ChangedAsync(scene.Project.Id, scene.Ticket);
            await notices.CommentedAsync(scene.Ticket, comment.Id, mentioned, scene.User);
            return ServiceResult<TicketDto>.Success(await BuildAsync(scene));
        }

        public async Task<ServiceResult<TicketDto>> EditCommentAsync(Guid commentId, SaveCommentRequest request)
        {
            var (scene, comment, problem) = await OpenCommentAsync(commentId);
            if (problem is not null)
                return problem;
            var mine = comment!.Actorid == scene!.User.Id;
            if (!(mine && scene.Rights.May(TicketPermissions.CommentEditOwn)) && !scene.Rights.May(TicketPermissions.CommentEditAll))
                return ServiceResult<TicketDto>.Fail(mine ? Text.Of("tickets.cannotEditOwnComments") : Text.Of("tickets.editOwnCommentsOnly"), HttpStatusCode.Forbidden);
            var (body, bodyProblem) = RichText.Normalize(request.Body, TicketImages.Of(fileRepository, comment.Projectticketid));
            if (bodyProblem is not null)
                return ServiceResult<TicketDto>.Fail(bodyProblem);
            if (body is null)
                return ServiceResult<TicketDto>.Fail(Text.Of("tickets.commentEmpty"));
            comment.Body = body;
            comment.Searchtext = searchText.Of(body);
            var mentioned = await mentions.CommentAsync(comment.Projectticketid, comment.Id, body);
            await unitOfWork.SaveChangesAsync();
            await news.ChangedAsync(scene.Project.Id, comment.Projectticketid);
            if (mentioned.Count > 0)
                await notices.MentionedAsync(comment.Projectticketid, mentioned, scene.User);
            return ServiceResult<TicketDto>.Success(await BuildAsync(scene));
        }

        public async Task<ServiceResult<TicketDto>> DeleteCommentAsync(Guid commentId)
        {
            var (scene, comment, problem) = await OpenCommentAsync(commentId);
            if (problem is not null)
                return problem;
            var own = comment!.Actorid == scene!.User.Id && scene.Rights.May(TicketPermissions.CommentDeleteOwn);
            if (!own && !scene.Rights.May(TicketPermissions.CommentDeleteAll))
                return ServiceResult<TicketDto>.Fail(Text.Of("tickets.deleteOwnCommentsOnly"), HttpStatusCode.Forbidden);
            comment.Isdeleted = true; // the row stays; the screen stops showing it
            await unitOfWork.SaveChangesAsync();
            await news.ChangedAsync(scene.Project.Id, comment.Projectticketid);
            return ServiceResult<TicketDto>.Success(await BuildAsync(scene));
        }

        // ---- Attachments ---------------------------------------------------------------------

        public async Task<ServiceResult<TicketDto>> AddFilesAsync(string? key, AddTicketFilesRequest request)
        {
            var (scene, problem) = await OpenAsync<TicketDto>(key, work: false);
            if (problem is not null)
                return problem;
            if (Needs<TicketDto>(scene!, TicketPermissions.FileAdd) is { } refused)
                return refused;
            var ids = (request.FileIds ?? []).Distinct().ToList();
            if (ids.Count == 0)
                return ServiceResult<TicketDto>.Fail(Text.Of("tickets.chooseFile"));
            foreach (var id in ids)
            {
                // A file is attached by the person who uploaded it, and to one ticket only.
                var file = await uploadRepository.GetByIdAsync(id);
                if (file is null || file.Actorid != scene!.User.Id)
                    return ServiceResult<TicketDto>.Fail(Text.Of("tickets.fileNotUploaded"));
                if (await fileRepository.AnyAsync(f => f.Fileid == id))
                    return ServiceResult<TicketDto>.Fail(Text.Of("tickets.fileAttachedElsewhere", new { name = file.Filename }));
                await fileRepository.AddAsync(new ProjectTicketFile { Fileid = id, Projectticketid = scene.Ticket });
            }
            await unitOfWork.SaveChangesAsync();
            await news.ChangedAsync(scene!.Project.Id, scene.Ticket);
            return ServiceResult<TicketDto>.Success(await BuildAsync(scene!));
        }

        public async Task<ServiceResult<TicketDto>> RemoveFileAsync(string? key, Guid fileId)
        {
            var (scene, problem) = await OpenAsync<TicketDto>(key, work: false);
            if (problem is not null)
                return problem;
            // Their own upload, or anyone's.
            var uploader = uploadRepository.Where(u => u.Id == fileId).Select(u => (Guid?)u.Actorid).FirstOrDefault();
            if (!MayRemove(scene!.Rights, uploader == scene.User.Id, TicketPermissions.FileDeleteOwn, TicketPermissions.FileDeleteAll)
                && Needs<TicketDto>(scene, uploader == scene.User.Id ? TicketPermissions.FileDeleteOwn : TicketPermissions.FileDeleteAll) is { } refused)
                return refused;
            var ticketId = scene!.Ticket;
            var link = fileRepository.Where(f => f.Fileid == fileId && f.Projectticketid == ticketId).FirstOrDefault();
            if (link is null)
                return ServiceResult<TicketDto>.Fail(Text.Of("tickets.attachmentNotFound"), HttpStatusCode.NotFound);
            fileRepository.Delete(link); // the link only: the file itself stays in the file store
            await unitOfWork.SaveChangesAsync();
            await news.ChangedAsync(scene.Project.Id, ticketId);
            return ServiceResult<TicketDto>.Success(await BuildAsync(scene));
        }

        // ---- Removing and creating -----------------------------------------------------------

        public async Task<ServiceResult<TicketDeletedDto>> DeleteAsync(string? key)
        {
            var (scene, problem) = await OpenAsync<TicketDeletedDto>(key, work: false);
            if (problem is not null)
                return problem;
            if (Needs<TicketDeletedDto>(scene!, TicketPermissions.Delete) is { } refused)
                return refused;
            return await ticketBook.DeleteAsync(scene.Project, scene.Ticket, scene.User) is { } notDone
                ? ServiceResult<TicketDeletedDto>.Fail(notDone.Message, notDone.Status)
                : ServiceResult<TicketDeletedDto>.Success(new TicketDeletedDto { ProjectCode = scene.Project.Code });
        }

        public async Task<ServiceResult<TicketFormDto>> GetFormAsync(string? code)
        {
            var (user, project, rights, grants, problem) = await OpenProjectAsync<TicketFormDto>(code, work: false);
            if (problem is not null)
                return problem;
            if (!rights.May(TicketPermissions.Create))
                return ServiceResult<TicketFormDto>.Fail(Text.Of("tickets.missingPermission", new { permission = TicketPermissions.Of(TicketPermissions.Create)!.Label }), HttpStatusCode.Forbidden);
            var projectId = project!.Id;
            var types = projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(projectId) && !t.TicketType!.Isdeleted)
                .Select(t => new { t.Tickettypeid, t.TicketType!.Name, t.TicketType.Kind, t.TicketType.Sortorder })
                .ToList();
            var tickets = ticketRepository
                .Where(t => t.Projectid == projectId && !t.Isdeleted && t.TicketType!.Kind != TicketTypeKind.SubTask
                    && (t.TicketType.Kind == TicketTypeKind.Epic || t.TicketStatus!.Category != TicketStatusCategory.Done))
                .Select(t => new { t.Id, t.Number, t.Title, t.TicketType!.Kind })
                .ToList();
            List<TicketRefDto> Of(TicketTypeKind kind) => tickets.Where(t => t.Kind == kind).OrderByDescending(t => t.Number)
                .Select(t => new TicketRefDto { Id = t.Id, Key = TicketKeys.Of(project.Code, t.Number), Title = t.Title }).ToList();
            return ServiceResult<TicketFormDto>.Success(new TicketFormDto
            {
                Project = projectAccess.HeaderOf(project, rights),
                Types = types.OrderBy(t => t.Sortorder).ThenBy(t => t.Name)
                    .Select(t => new TicketTypeOptionDto { Id = t.Tickettypeid, Name = t.Name, Kind = t.Kind.ToString() }).ToList(),
                Priorities = await PrioritiesAsync(),
                People = await WorkersAsync(grants!, project),
                Epics = Of(TicketTypeKind.Epic),
                Tickets = Of(TicketTypeKind.Standard),
                Sprints = SprintOptions(sprintRepository.Where(s => s.Projectid == projectId && s.Completedat == null).ToList()),
                Fields = FieldsOf(projectId, null, null).SelectMany(f => f.RequiredOn.Select(typeId => new TicketFormFieldDto
                {
                    TypeId = typeId, Id = f.Field.Id, Name = f.Field.Name, Type = f.Field.Type, Options = f.Field.Options
                })).ToList()
            });
        }

        public async Task<ServiceResult<TicketCreatedDto>> CreateAsync(string? code, CreateTicketRequest request)
        {
            var (user, project, rights, _, problem) = await OpenProjectAsync<TicketCreatedDto>(code, work: false);
            if (problem is not null)
                return problem;
            if (!rights.May(TicketPermissions.Create))
                return ServiceResult<TicketCreatedDto>.Fail(project!.Isarchived ? Text.Of("tickets.archivedReadOnly")
                    : Text.Of("tickets.missingPermission", new { permission = TicketPermissions.Of(TicketPermissions.Create)!.Label }), HttpStatusCode.Forbidden);
            if (request.OwnerId is not null && !rights.May(TicketPermissions.Assign))
                return ServiceResult<TicketCreatedDto>.Fail(Text.Of("tickets.missingAssign", new { permission = TicketPermissions.Of(TicketPermissions.Assign)!.Label }), HttpStatusCode.Forbidden);
            var (ticket, notDone) = await ticketBook.OpenAsync(project!,
                new NewTicket(request.TypeId, request.Title, request.Description, request.PriorityId, request.OwnerId, request.ParentId, request.SprintId, request.Fields), user!);
            if (notDone is not null)
                return ServiceResult<TicketCreatedDto>.Fail(notDone.Message, notDone.Status);
            // Opened for someone, or mentioning people: they hear it.
            if (ticket!.Owneruserid is not null)
                await notices.AssignedAsync(ticket.Id, user!);
            var mentioned = RichText.MentionsOf(ticket.Description);
            if (mentioned.Count > 0)
                await notices.MentionedAsync(ticket.Id, mentioned.ToList(), user!);
            return ServiceResult<TicketCreatedDto>.Success(new TicketCreatedDto { Id = ticket.Id, Key = TicketKeys.Of(project!.Code, ticket.Number) });
        }

        // ---- Labels, links, watchers, time, copying ---------------------------------------------

        public Task<ServiceResult<TicketDto>> SetLabelsAsync(string? key, SetLabelsRequest request) =>
            ChangeAsync(key, TicketPermissions.Edit, scene => parts.SetLabelsAsync(scene.Project, scene.Ticket, request.Names));

        public Task<ServiceResult<TicketDto>> AddLinkAsync(string? key, AddLinkRequest request) =>
            ChangeAsync(key, TicketPermissions.Link, scene => parts.AddLinkAsync(scene.Project, scene.Ticket, request.TypeId, request.OtherKey, request.Outward, scene.User));

        // Only a link the caller sees: one to a project they cannot browse is, for them, not on the ticket.
        public Task<ServiceResult<TicketDto>> RemoveLinkAsync(string? key, Guid linkId) =>
            ChangeAsync(key, TicketPermissions.Link, scene => LinksOf(scene).Any(l => l.Id == linkId)
                ? parts.RemoveLinkAsync(scene.Ticket, linkId)
                : Task.FromResult<TicketProblem?>(new(Text.Of("tickets.linkNotOnTicket"), HttpStatusCode.NotFound)));

        public Task<ServiceResult<TicketDto>> LogWorkAsync(string? key, LogWorkRequest request) =>
            ChangeAsync(key, TicketPermissions.WorklogAdd, scene => parts.LogWorkAsync(scene.Ticket, request, scene.User));

        // Anyone's with "Delete all work logs", their own with "Delete own work logs" (TicketParts checks whose it is).
        public async Task<ServiceResult<TicketDto>> RemoveWorklogAsync(string? key, Guid worklogId)
        {
            var (scene, problem) = await OpenAsync<TicketDto>(key, work: false);
            if (problem is not null)
                return problem;
            var all = scene!.Rights.May(TicketPermissions.WorklogDeleteAll);
            if (!all && Needs<TicketDto>(scene, TicketPermissions.WorklogDeleteOwn) is { } refused)
                return refused;
            if (await parts.RemoveWorklogAsync(scene.Ticket, worklogId, scene.User, all) is { } notDone)
                return ServiceResult<TicketDto>.Fail(notDone.Message, notDone.Status);
            await news.ChangedAsync(scene.Project.Id, scene.Ticket);
            return ServiceResult<TicketDto>.Success(await BuildAsync(scene));
        }

        // Whether someone may remove a row of the ticket (an attachment, a work log, a comment): anyone's with the "all" right, their own with the "own" one.
        private static bool MayRemove(ProjectRights rights, bool own, string ownCode, string allCode) =>
            rights.May(allCode) || (own && rights.May(ownCode));

        public Task<ServiceResult<TicketDto>> SetVersionsAsync(string? key, SetTicketVersionsRequest request) =>
            ChangeAsync(key, TicketPermissions.Edit, scene => request.Kind is TicketVersionKinds.Fix or TicketVersionKinds.Affects
                ? parts.SetVersionsAsync(scene.Project, scene.Ticket, request.Kind, request.Ids)
                : Task.FromResult<TicketProblem?>(new(Text.Of("tickets.versionKind"))));

        public Task<ServiceResult<TicketDto>> SetComponentsAsync(string? key, SetTicketIdsRequest request) =>
            ChangeAsync(key, TicketPermissions.Edit, scene => parts.SetComponentsAsync(scene.Project, scene.Ticket, request.Ids));

        public Task<ServiceResult<TicketDto>> AddWebLinkAsync(string? key, AddWebLinkRequest request) =>
            ChangeAsync(key, TicketPermissions.Link, scene => parts.AddWebLinkAsync(scene.Ticket, request, scene.User));

        public Task<ServiceResult<TicketDto>> RemoveWebLinkAsync(string? key, Guid linkId) =>
            ChangeAsync(key, TicketPermissions.Link, scene => parts.RemoveWebLinkAsync(scene.Ticket, linkId));

        // Everyone who may see the project votes for themselves (not in an archived one).
        public async Task<ServiceResult<TicketDto>> VoteAsync(string? key, VoteRequest request)
        {
            var (scene, problem) = await OpenAsync<TicketDto>(key, work: false);
            if (problem is not null)
                return problem;
            if (scene!.Project.Isarchived)
                return ServiceResult<TicketDto>.Fail(Text.Of("tickets.archivedReadOnly"), HttpStatusCode.Forbidden);
            if (await parts.VoteAsync(scene.Ticket, scene.User, request.Vote) is { } notDone)
                return ServiceResult<TicketDto>.Fail(notDone.Message, notDone.Status);
            await news.ChangedAsync(scene.Project.Id, scene.Ticket);
            return ServiceResult<TicketDto>.Success(await BuildAsync(scene));
        }

        // Who may comment reacts to a comment (the same emoji again takes it back).
        public async Task<ServiceResult<TicketDto>> ReactAsync(Guid commentId, ReactRequest request)
        {
            var (scene, _, problem) = await OpenCommentAsync(commentId);
            if (problem is not null)
                return problem;
            if (Needs<TicketDto>(scene!, TicketPermissions.CommentAdd) is { } refused)
                return refused;
            if (await parts.ReactAsync(commentId, request.Emoji, scene!.User) is { } notDone)
                return ServiceResult<TicketDto>.Fail(notDone.Message, notDone.Status);
            await news.ChangedAsync(scene.Project.Id, scene.Ticket);
            return ServiceResult<TicketDto>.Success(await BuildAsync(scene));
        }

        // ---- Moving to another project -------------------------------------------------------

        // Who may edit the ticket may move it to a project they may create tickets in.
        public async Task<ServiceResult<TicketMoveFormDto>> GetMoveFormAsync(string? key)
        {
            var (scene, problem) = await OpenAsync<TicketMoveFormDto>(key, work: false);
            if (problem is not null)
                return problem;
            if (Needs<TicketMoveFormDto>(scene!, TicketPermissions.Edit) is { } refused)
                return refused;
            var ticket = ticketRepository.Where(t => t.Id == scene!.Ticket).First();
            var type = (await typeRepository.GetByIdAsync(ticket.Tickettypeid))!;
            var status = await statusRepository.GetByIdAsync(ticket.Ticketstatusid);
            var subTasks = ticketRepository.Where(t => t.Parentticketid == ticket.Id && !t.Isdeleted).Count();
            var form = new TicketMoveFormDto
            {
                Key = TicketKeys.Of(scene!.Project.Code, ticket.Number),
                Kind = type.Kind.ToString(),
                Type = type.Name,
                Status = status?.Name ?? string.Empty,
                SubTasks = type.Kind == TicketTypeKind.Standard ? subTasks : 0,
                Problem = type.Kind == TicketTypeKind.SubTask ? Text.Of("tickets.subTaskMovesWithParent")
                    : type.Kind == TicketTypeKind.Epic && subTasks > 0 ? Text.Of("tickets.epicHasTickets")
                    : null
            };
            var statuses = (await statusRepository.GetAllAsync()).ToDictionary(s => s.Id);
            var types = (await typeRepository.GetAllAsync()).Where(t => !t.Isdeleted && t.Kind == type.Kind).ToDictionary(t => t.Id);
            foreach (var other in (await projectRepository.GetAllAsync()).Where(p => !p.Isdeleted && !p.Isarchived && p.Id != scene.Project.Id).OrderBy(p => p.Name))
            {
                if (!projectAccess.RightsOf(scene.Grants, scene.User, other).May(TicketPermissions.Create))
                    continue;
                var setupId = setups.SetupIdOf(other);
                var used = projectTypeRepository.Where(t => t.Ticketsetupid == setupId).ToList().Where(t => types.ContainsKey(t.Tickettypeid)).ToList();
                if (used.Count == 0)
                    continue;
                var flowIds = used.Select(u => u.Ticketworkflowid).Distinct().ToList();
                var flows = workflowRepository.Where(w => flowIds.Contains(w.Id)).ToList().ToDictionary(w => w.Id);
                var moves = transitionRepository.Where(t => flowIds.Contains(t.Ticketworkflowid)).ToList().ToLookup(t => t.Ticketworkflowid);
                form.Projects.Add(new MoveTargetDto
                {
                    Code = other.Code,
                    Name = other.Name,
                    Types = used.Select(u => new MoveTargetTypeDto
                    {
                        Id = u.Tickettypeid,
                        Name = types[u.Tickettypeid].Name,
                        Statuses = flows.TryGetValue(u.Ticketworkflowid, out var flow)
                            ? TicketFlow.StatusesOf(flow, moves[flow.Id]).Where(statuses.ContainsKey).Select(id => statuses[id])
                                .OrderBy(s => s.Category).ThenBy(s => s.Name)
                                .Select(s => new MoveTargetStatusDto { Id = s.Id, Name = s.Name, Category = s.Category.ToString() }).ToList()
                            : []
                    }).OrderBy(t => t.Name).ToList()
                });
            }
            return ServiceResult<TicketMoveFormDto>.Success(form);
        }

        public async Task<ServiceResult<TicketDto>> MoveToProjectAsync(string? key, MoveTicketRequest request)
        {
            var (scene, problem) = await OpenAsync<TicketDto>(key, work: false);
            if (problem is not null)
                return problem;
            if (Needs<TicketDto>(scene!, TicketPermissions.Edit) is { } refused)
                return refused;
            if (projectAccess.Find(request.ProjectCode) is not { Isarchived: false } to)
                return ServiceResult<TicketDto>.Fail(Text.Of("tickets.chooseTargetProject"));
            var rightsThere = projectAccess.RightsOf(scene!.Grants, scene.User, to);
            if (!rightsThere.May(TicketPermissions.Create)) // never someone who cannot browse it: its name is not told to them either
                return ServiceResult<TicketDto>.Fail(Text.Of("tickets.cannotCreateIn", new { project = rightsThere.CanBrowse ? to.Name : Text.Of("tickets.thatProject") }), HttpStatusCode.Forbidden);
            if (request.TypeId is not Guid typeId || request.StatusId is not Guid statusId)
                return ServiceResult<TicketDto>.Fail(Text.Of("tickets.chooseTypeAndStatus"));
            var (moved, notDone) = await ticketBook.MoveToProjectAsync(scene.Project, scene.Ticket, to, new TicketRelocation(typeId, statusId), scene.User);
            if (notDone is not null)
                return ServiceResult<TicketDto>.Fail(notDone.Message, notDone.Status);
            return ServiceResult<TicketDto>.Success(await BuildAsync(new Scene(scene.User, to, rightsThere, scene.Grants, moved!.Id)));
        }

        // Someone who may only see the project watches (or stops watching) for themselves; the others change the list. Only
        // the people added are checked: a watcher who can no longer see the project (or was removed) stops nobody's change and
        // drops out of the list as it is written (TicketBook).
        public async Task<ServiceResult<TicketDto>> SetWatchersAsync(string? key, SetWatchersRequest request)
        {
            var (scene, problem) = await OpenAsync<TicketDto>(key, work: false);
            if (problem is not null)
                return problem;
            if (scene!.Project.Isarchived)
                return ServiceResult<TicketDto>.Fail(Text.Of("tickets.archivedReadOnly"), HttpStatusCode.Forbidden);
            var listed = WatcherIdsOf(scene.Ticket);
            var watching = WatchersOf(scene).Select(p => p.Id).ToHashSet();
            // A screen sends the list it showed: who is listed but no longer watches is left out of it.
            var asked = (request.People ?? []).Distinct().Where(id => !listed.Contains(id) || watching.Contains(id)).ToList();
            if (!scene.Rights.May(TicketPermissions.Watchers))
            {
                var wanted = asked.ToHashSet();
                if (!wanted.SetEquals(watching.Append(scene.User.Id)) && !wanted.SetEquals(watching.Where(id => id != scene.User.Id)))
                    return ServiceResult<TicketDto>.Fail(Text.Of("tickets.watchYourselfOnly"), HttpStatusCode.Forbidden);
            }
            // Someone added is someone who can see the project.
            var users = (await userRepository.GetAllAsync()).ToDictionary(u => u.Id);
            foreach (var id in asked.Where(added => !listed.Contains(added)))
                if (!users.TryGetValue(id, out var person) || person.Isdeleted || !projectAccess.RightsOf(scene.Grants, person, scene.Project).CanBrowse)
                    return ServiceResult<TicketDto>.Fail(users.TryGetValue(id, out var someone) ? Text.Of("tickets.cannotSeeProject", new { name = PersonName.Of(someone) }) : Text.Of("tickets.personNotFound"));
            return await ticketBook.SetWatchersAsync(scene.Project, scene.Ticket, asked) is { } notDone
                ? ServiceResult<TicketDto>.Fail(notDone.Message, notDone.Status)
                : ServiceResult<TicketDto>.Success(await BuildAsync(scene));
        }

        public async Task<ServiceResult<TicketCreatedDto>> CopyAsync(string? key)
        {
            var (scene, problem) = await OpenAsync<TicketCreatedDto>(key, work: false);
            if (problem is not null)
                return problem;
            if (Needs<TicketCreatedDto>(scene!, TicketPermissions.Create) is { } refused)
                return refused;
            var (copy, notDone) = await ticketBook.CopyAsync(scene!.Project, scene.Ticket, scene.User);
            return notDone is not null
                ? ServiceResult<TicketCreatedDto>.Fail(notDone.Message, notDone.Status)
                : ServiceResult<TicketCreatedDto>.Success(new TicketCreatedDto { Id = copy!.Id, Key = TicketKeys.Of(scene.Project.Code, copy.Number) });
        }

        // What a request needs (a TicketPermissions code): null when the caller has it, else the refusal naming it.
        private static ServiceResult<T>? Needs<T>(Scene scene, string code) =>
            scene.Rights.May(code)
                ? null
                : ServiceResult<T>.Fail(scene.Project.Isarchived
                    ? Text.Of("tickets.archivedReadOnly")
                    : Text.Of("tickets.missingPermission", new { permission = TicketPermissions.Of(code)?.Label ?? code }), HttpStatusCode.Forbidden);

        // A change of the ticket's own rows by someone who has the permission it needs; the answer is the ticket afterwards.
        private async Task<ServiceResult<TicketDto>> ChangeAsync(string? key, string needs, Func<Scene, Task<TicketProblem?>> change)
        {
            var (scene, problem) = await OpenAsync<TicketDto>(key, work: false);
            if (problem is not null)
                return problem;
            if (Needs<TicketDto>(scene!, needs) is { } refused)
                return refused;
            if (await change(scene!) is { } notDone)
                return ServiceResult<TicketDto>.Fail(notDone.Message, notDone.Status);
            await news.ChangedAsync(scene!.Project.Id, scene.Ticket);
            return ServiceResult<TicketDto>.Success(await BuildAsync(scene));
        }

        // The people on the ticket's watch list (people only: user decision 2026-10-30), whether or not they still watch.
        private List<Guid> WatcherIdsOf(Guid ticketId)
        {
            var listId = ticketRepository.Where(t => t.Id == ticketId).Select(t => t.Watchassignmentid).FirstOrDefault();
            if (listId is not Guid id)
                return [];
            return assignmentRepository.Where(a => a.Id == id).SelectMany(a => a.Assignees)
                .Where(a => a.Userid != null && !a.Isexcluded).Select(a => a.Userid!.Value).ToList();
        }

        // The people watching the ticket: those of its list who can see its project (one removed, or who may no longer, is not shown).
        private List<User> WatchersOf(Scene scene)
        {
            var people = WatcherIdsOf(scene.Ticket);
            return people.Count == 0 ? [] : userRepository.Where(u => people.Contains(u.Id)).ToList()
                .Where(u => projectAccess.RightsOf(scene.Grants, u, scene.Project).CanBrowse).ToList();
        }

        // A link of the ticket as the caller sees it: the phrase read from this side and the other ticket's key, title and status.
        private sealed record SeenLink(Guid Id, string Phrase, string Key, string Title, Guid StatusId);

        // The ticket's links the caller may see, from either side: to a ticket not removed, in a project they may browse (not a
        // removed one). A link to a project hidden from them is not shown, nor can they remove it.
        private List<SeenLink> LinksOf(Scene scene)
        {
            var ticketId = scene.Ticket;
            var outward = linkRepository.Where(l => l.Sourceticketid == ticketId && !l.Target!.Isdeleted)
                .Select(l => new { l.Id, Phrase = l.LinkType!.Outwardname, l.Target!.Projectid, l.Target.Number, l.Target.Title, l.Target.Ticketstatusid })
                .ToList();
            var inward = linkRepository.Where(l => l.Targetticketid == ticketId && !l.Source!.Isdeleted)
                .Select(l => new { l.Id, Phrase = l.LinkType!.Inwardname, l.Source!.Projectid, l.Source.Number, l.Source.Title, l.Source.Ticketstatusid })
                .ToList();
            var all = outward.Concat(inward).ToList();
            var seen = Browsable(scene, all.Select(l => l.Projectid));
            return all.Where(l => seen.ContainsKey(l.Projectid))
                .Select(l => new SeenLink(l.Id, l.Phrase, TicketKeys.Of(seen[l.Projectid].Code, l.Number), l.Title, l.Ticketstatusid))
                .ToList();
        }

        // Of these projects, the ones the caller may browse (not removed ones), by Id.
        private Dictionary<Guid, Project> Browsable(Scene scene, IEnumerable<Guid> projectIds)
        {
            var ids = projectIds.Distinct().ToList();
            return ids.Count == 0 ? new Dictionary<Guid, Project>() : projectRepository.Where(p => ids.Contains(p.Id) && !p.Isdeleted).ToList()
                .Where(p => projectAccess.RightsOf(scene.Grants, scene.User, p).CanBrowse)
                .ToDictionary(p => p.Id);
        }

        // ---- Who is asking, about what -------------------------------------------------------

        private async Task<(User? User, Project? Project, ProjectRights Rights, Grants? Grants, ServiceResult<T>? Problem)> OpenProjectAsync<T>(string? code, bool work)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return (null, null, ProjectRights.None, null, ServiceResult<T>.Fail(ChooseWho, HttpStatusCode.Forbidden));
            var project = projectAccess.Find(code);
            if (project is null)
                return (user, null, ProjectRights.None, null, ServiceResult<T>.Fail(Text.Of("common.projectNotFound"), HttpStatusCode.NotFound));
            var grants = await permissionResolver.LoadAsync();
            var rights = projectAccess.RightsOf(grants, user, project);
            if (!rights.CanBrowse)
                return (user, project, rights, grants, ServiceResult<T>.Fail(CannotSee, HttpStatusCode.Forbidden));
            if (work && !rights.CanWork)
                return (user, project, rights, grants, ServiceResult<T>.Fail(CannotWork, HttpStatusCode.Forbidden));
            return (user, project, rights, grants, null);
        }

        // The ticket of a key (ERP-12), for someone who may see its project (work: who may change it).
        private async Task<(Scene? Scene, ServiceResult<T>? Problem)> OpenAsync<T>(string? key, bool work)
        {
            // The ticket where it is now (an old key of a moved ticket opens it too; the screen shows its current key).
            if (projectAccess.FindTicket(key) is not (Project found, ProjectTicket ticket))
                return (null, ServiceResult<T>.Fail(Text.Of("tickets.notFound"), HttpStatusCode.NotFound));
            var (user, project, rights, grants, problem) = await OpenProjectAsync<T>(found.Code, work);
            if (problem is not null)
                return (null, problem);
            return (new Scene(user!, project!, rights, grants!, ticket.Id), null);
        }

        // A comment (tracked, to change it) with the scene of its ticket.
        private async Task<(Scene? Scene, ProjectTicketComment? Comment, ServiceResult<TicketDto>? Problem)> OpenCommentAsync(Guid commentId)
        {
            static ServiceResult<TicketDto> Missing() => ServiceResult<TicketDto>.Fail(Text.Of("tickets.commentNotFound"), HttpStatusCode.NotFound);

            var user = await projectAccess.CallerAsync();
            if (user is null)
                return (null, null, ServiceResult<TicketDto>.Fail(ChooseWho, HttpStatusCode.Forbidden));
            var comment = await commentRepository.GetByIdAsync(commentId);
            if (comment is null || comment.Isdeleted)
                return (null, null, Missing());
            var ticketId = comment.Projectticketid;
            var projectId = ticketRepository.Where(t => t.Id == ticketId && !t.Isdeleted).Select(t => (Guid?)t.Projectid).FirstOrDefault();
            var project = projectId is Guid id ? await projectRepository.GetByIdAsync(id) : null;
            if (project is null || project.Isdeleted)
                return (null, null, Missing());
            var grants = await permissionResolver.LoadAsync();
            var rights = projectAccess.RightsOf(grants, user, project);
            return rights.CanBrowse
                ? (new Scene(user, project, rights, grants, ticketId), comment, null)
                : (null, null, ServiceResult<TicketDto>.Fail(CannotSee, HttpStatusCode.Forbidden));
        }

        // ---- The screen ----------------------------------------------------------------------

        private async Task<TicketDto> BuildAsync(Scene scene)
        {
            var (user, project, rights, grants, ticketId) = scene;
            var ticket = ticketRepository.Where(t => t.Id == ticketId).First(); // as it is now (not tracked)
            var types = (await typeRepository.GetAllAsync()).ToDictionary(t => t.Id);
            var statuses = (await statusRepository.GetAllAsync()).ToDictionary(s => s.Id);
            var priorities = await priorityRepository.GetAllAsync();
            var users = (await userRepository.GetAllAsync()).ToDictionary(u => u.Id);
            var type = types[ticket.Tickettypeid];
            var status = statuses[ticket.Ticketstatusid];
            string? NameOf(Guid? id) => id is Guid person && users.TryGetValue(person, out var found) ? PersonName.Of(found) : null;

            var projectId = project.Id;
            // Moves: the type's workflow in this project, from the present status.
            var moves = new List<TicketMoveDto>();
            if (rights.May(TicketPermissions.Transition))
            {
                var typeId = ticket.Tickettypeid;
                var flowId = projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(projectId) && t.Tickettypeid == typeId)
                    .Select(t => (Guid?)t.Ticketworkflowid).FirstOrDefault();
                var transitions = flowId is Guid flow ? transitionRepository.Where(t => t.Ticketworkflowid == flow).ToList() : null;
                if (transitions is not null)
                    moves = TicketFlow.MovesFrom(transitions, ticket.Ticketstatusid, await moveRights.ForAsync(user, transitions, grants))
                        .Where(m => statuses.ContainsKey(m.ToStatusId))
                        .Select(m => new TicketMoveDto
                        {
                            TransitionId = m.TransitionId,
                            Name = m.Name,
                            ToStatus = statuses[m.ToStatusId].Name,
                            ToCategory = statuses[m.ToStatusId].Category.ToString()
                        })
                        .ToList();
            }

            // The tickets under it, and the types a new one may be (by kind: under an epic standard tickets, under a standard ticket sub-tasks).
            var children = BacklogRanks.InOrder(
                    ticketRepository.Where(t => t.Parentticketid == ticketId && !t.Isdeleted)
                        .Select(t => new { t.Id, t.Number, t.Title, t.Tickettypeid, t.Ticketstatusid, t.Owneruserid, t.Backlogrank }).ToList(),
                    c => c.Backlogrank, c => c.Number)
                .ToList();
            TicketTypeKind? childKind = type.Kind switch
            {
                TicketTypeKind.Epic => TicketTypeKind.Standard,
                TicketTypeKind.Standard => TicketTypeKind.SubTask,
                _ => null
            };
            var childTypes = new List<TicketTypeOptionDto>();
            if (rights.May(TicketPermissions.Create) && childKind is not null)
            {
                var used = projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(projectId)).Select(t => t.Tickettypeid).ToList();
                childTypes = types.Values.Where(t => used.Contains(t.Id) && !t.Isdeleted && t.Kind == childKind)
                    .OrderBy(t => t.Sortorder).ThenBy(t => t.Name)
                    .Select(t => new TicketTypeOptionDto { Id = t.Id, Name = t.Name, Kind = t.Kind.ToString() })
                    .ToList();
            }

            // The parents it may have: an epic for a standard ticket, a standard ticket for a sub-task.
            var parents = new List<TicketRefDto>();
            if (rights.May(TicketPermissions.Edit) && type.Kind != TicketTypeKind.Epic)
            {
                var wanted = type.Kind == TicketTypeKind.SubTask ? TicketTypeKind.Standard : TicketTypeKind.Epic;
                parents = ticketRepository
                    .Where(t => t.Projectid == projectId && !t.Isdeleted && t.Id != ticketId && t.TicketType!.Kind == wanted)
                    .Select(t => new { t.Id, t.Number, t.Title }).ToList()
                    .OrderByDescending(t => t.Number)
                    .Select(t => new TicketRefDto { Id = t.Id, Key = TicketKeys.Of(project.Code, t.Number), Title = t.Title })
                    .ToList();
            }

            var files = fileRepository.Where(f => f.Projectticketid == ticketId)
                .Select(f => new { f.Fileid, f.File!.Filename, f.File.Createdat, f.File.Contenttype, f.File.Size, f.File.Actorid }).ToList()
                .OrderBy(f => f.Createdat)
                .Select(f => new TicketFileDto
                {
                    Id = f.Fileid,
                    Name = f.Filename,
                    Url = fileLinks.UrlOf(f.Fileid),
                    IsImage = FileTypes.IsImage(f.Contenttype),
                    Size = f.Size,
                    CanRemove = MayRemove(rights, f.Actorid == user.Id, TicketPermissions.FileDeleteOwn, TicketPermissions.FileDeleteAll)
                })
                .ToList();

            var comments = commentRepository.Where(c => c.Projectticketid == ticketId && !c.Isdeleted)
                .OrderBy(c => c.Createdat)
                .Select(c => new { c.Id, c.Actorid, c.Body, c.Createdat, c.Updatedat }).ToList()
                .Select(c => new TicketCommentDto
                {
                    Id = c.Id,
                    AuthorId = c.Actorid,
                    AuthorName = NameOf(c.Actorid) ?? Text.Of("tickets.system"),
                    Body = c.Body,
                    CreatedAt = c.Createdat,
                    UpdatedAt = c.Updatedat,
                    CanEdit = (c.Actorid == user.Id && rights.May(TicketPermissions.CommentEditOwn)) || rights.May(TicketPermissions.CommentEditAll),
                    CanDelete = (c.Actorid == user.Id && rights.May(TicketPermissions.CommentDeleteOwn)) || rights.May(TicketPermissions.CommentDeleteAll)
                })
                .ToList();

            // The comments' reactions, each emoji once (in the order they came).
            var commentIds = comments.Select(c => c.Id).ToList();
            var reactions = commentIds.Count == 0 ? []
                : reactionRepository.Where(r => commentIds.Contains(r.Projectticketcommentid)).Select(r => new { r.Projectticketcommentid, r.Userid, r.Emoji, r.Createdat }).ToList();
            foreach (var comment in comments)
                comment.Reactions = reactions.Where(r => r.Projectticketcommentid == comment.Id).GroupBy(r => r.Emoji, StringComparer.Ordinal)
                    .OrderBy(g => g.Min(r => r.Createdat))
                    .Select(g => new TicketReactionDto
                    {
                        Emoji = g.Key, Count = g.Count(), Mine = g.Any(r => r.Userid == user.Id), Names = g.Select(r => NameOf(r.Userid) ?? Text.Of("notifications.someone")).ToList()
                    }).ToList();

            // How it ended, and when (the change that gave it its resolution; one opened done, or done before resolutions: its last move).
            var resolutionList = resolutionRepository.Where(r => true).OrderBy(r => r.Sortorder).ThenBy(r => r.Name).ToList();
            DateTime? resolvedAt = null;
            if (ticket.Ticketresolutionid is not null)
                resolvedAt = changeRepository.Where(c => c.Projectticketid == ticketId && c.Items.Any(i => i.Field == TicketColumns.Resolution && i.Oldvalue == null))
                        .OrderByDescending(c => c.Number).Select(c => (DateTime?)c.Createdat).FirstOrDefault()
                    ?? changeRepository.Where(c => c.Projectticketid == ticketId && c.Oldstatusid != null)
                        .OrderByDescending(c => c.Number).Select(c => (DateTime?)c.Createdat).FirstOrDefault()
                    ?? ticket.Createdat;

            // Its versions and components (the project's), its votes and its links to pages.
            var versionRows = versionRepository.Where(v => v.Projectid == projectId && !v.Isdeleted).OrderBy(v => v.Sortorder).ThenBy(v => v.Name).ToList();
            var ticketVersions = ticketVersionRepository.Where(v => v.Projectticketid == ticketId).ToList();
            static TicketVersionDto VersionOf(ProjectVersion v) => new() { Id = v.Id, Name = v.Name, IsReleased = v.Isreleased, IsArchived = v.Isarchived };
            List<TicketVersionDto> VersionsOf(string kind) =>
                versionRows.Where(v => ticketVersions.Any(t => t.Kind == kind && t.Projectversionid == v.Id)).Select(VersionOf).ToList();
            var componentRows = componentRepository.Where(c => c.Projectid == projectId && !c.Isdeleted).OrderBy(c => c.Name).ToList();
            var ticketComponents = ticketComponentRepository.Where(c => c.Projectticketid == ticketId).Select(c => c.Projectcomponentid).ToHashSet();
            var voters = voteRepository.Where(v => v.Projectticketid == ticketId).Select(v => v.Userid).ToList();
            var webLinks = webLinkRepository.Where(l => l.Projectticketid == ticketId).OrderBy(l => l.Createdat)
                .Select(l => new TicketWebLinkDto { Id = l.Id, Url = l.Url, Title = l.Title }).ToList();

            var parent = ticket.Parentticketid is Guid parentId
                ? ticketRepository.Where(t => t.Id == parentId).Select(t => new { t.Number, t.Title, t.Projectsprintid }).FirstOrDefault()
                : null;
            // The sprint it is in: its own, or (a sub-task) its parent's. The project's sprints also name the ones its history tells of.
            var sprints = sprintRepository.Where(s => s.Projectid == projectId).ToList();
            var planned = type.Kind == TicketTypeKind.Standard;
            var sprintId = type.Kind == TicketTypeKind.SubTask ? parent?.Projectsprintid : ticket.Projectsprintid;
            // The names the texts' mentions show, and who may be mentioned (who can see the project).
            var mentioned = comments.Select(c => (string?)c.Body).Append(ticket.Description)
                .SelectMany(RichText.MentionsOf).Distinct()
                .Select(id => new PersonOptionDto { Id = id, Name = NameOf(id) ?? Text.Of("chat.unknownPerson") }).ToList();
            List<PersonOptionDto> mentionable = !(rights.May(TicketPermissions.CommentAdd) || rights.May(TicketPermissions.Edit)) ? [] : users.Values
                .Where(u => !u.Isdeleted && projectAccess.RightsOf(grants, u, project).CanBrowse)
                .Select(u => new PersonOptionDto { Id = u.Id, Name = PersonName.Of(u) })
                .OrderBy(p => p.Name).ToList();

            // Labels, links (from either side), watchers, time, custom fields, the processes started from it.
            var labelNames = ticketLabelRepository.Where(l => l.Projectticketid == ticketId).Select(l => l.Label!.Name).OrderBy(n => n).ToList();
            var links = LinksOf(scene)
                .Select(l => new TicketLinkDto
                {
                    Id = l.Id,
                    Phrase = l.Phrase,
                    Key = l.Key,
                    Title = l.Title,
                    Status = statuses.TryGetValue(l.StatusId, out var linked) ? linked.Name : string.Empty,
                    Category = linked?.Category.ToString() ?? string.Empty
                }).OrderBy(l => l.Phrase).ThenBy(l => l.Key).ToList();
            var watchers = WatchersOf(scene);
            var logs = worklogRepository.Where(w => w.Projectticketid == ticketId).OrderByDescending(w => w.Startedat).ToList();
            var spent = logs.Sum(w => w.Minutes);
            var fieldsHere = FieldsOf(projectId, ticket.Tickettypeid, ticketId).Select(f => f.Field).ToList();
            foreach (var field in fieldsHere.Where(f => f.Type == "User" && f.Value is not null))
                field.Shown = Guid.TryParse(field.Value, out var person) ? NameOf(person) : null;
            var processes = instanceRepository.Where(i => i.Projectticketid == ticketId).OrderByDescending(i => i.Startedat)
                .Select(i => new { i.Id, i.Requestnumber, Name = i.TemplateWorkflow!.Name, i.Status }).ToList()
                .Select(i => new TicketProcessDto { InstanceId = i.Id, Number = i.Requestnumber, Name = i.Name, Status = i.Status.ToString() }).ToList();
            var startable = new List<TicketOptionDto>();
            if (rights.CanWork)
            {
                var templates = templateRepository.Where(t => !t.Isdeleted && !t.Isreport && !t.Isbackground).Select(t => new { t.Id, t.Name }).ToList();
                var may = await startAccess.StartableByAsync(templates.Select(t => t.Id), user.Id);
                startable = templates.Where(t => may.Contains(t.Id)).OrderBy(t => t.Name).Select(t => new TicketOptionDto { Id = t.Id, Name = t.Name }).ToList();
            }
            return new TicketDto
            {
                Id = ticket.Id,
                Key = TicketKeys.Of(project.Code, ticket.Number),
                Project = projectAccess.HeaderOf(project, rights),
                Title = ticket.Title,
                Description = ticket.Description,
                Type = type.Name,
                Kind = type.Kind.ToString(),
                Status = status.Name,
                Category = status.Category.ToString(),
                Moves = moves,
                PriorityId = ticket.Ticketpriorityid,
                Priority = priorities.FirstOrDefault(p => p.Id == ticket.Ticketpriorityid)?.Name,
                OwnerId = ticket.Owneruserid,
                OwnerName = NameOf(ticket.Owneruserid),
                ReporterId = ticket.Reporteruserid,
                ReporterName = NameOf(ticket.Reporteruserid) ?? string.Empty,
                ParentId = ticket.Parentticketid,
                ParentKey = parent is null ? null : TicketKeys.Of(project.Code, parent.Number),
                ParentTitle = parent?.Title,
                DueDate = ticket.Duedate?.ToString(TicketColumns.DayFormat, CultureInfo.InvariantCulture),
                IsPlanned = planned,
                SprintId = sprintId,
                Sprint = sprints.FirstOrDefault(s => s.Id == sprintId)?.Name,
                StoryPoints = ticket.Storypoints,
                CreatedAt = ticket.Createdat,
                UpdatedAt = ticket.Updatedat,
                Priorities = rights.May(TicketPermissions.Edit) ? Options(priorities) : [],
                People = rights.May(TicketPermissions.Assign) ? await WorkersAsync(grants, project) : [],
                Sprints = rights.May(TicketPermissions.Edit) && planned ? SprintOptions(sprints, sprintId) : [],
                Parents = parents,
                CanHaveParent = type.Kind != TicketTypeKind.Epic,
                NeedsParent = type.Kind == TicketTypeKind.SubTask,
                Children = children.Select(c => new TicketChildDto
                {
                    Id = c.Id,
                    Key = TicketKeys.Of(project.Code, c.Number),
                    Title = c.Title,
                    Type = types.TryGetValue(c.Tickettypeid, out var childType) ? childType.Name : string.Empty,
                    Status = statuses.TryGetValue(c.Ticketstatusid, out var childStatus) ? childStatus.Name : string.Empty,
                    Category = childStatus?.Category.ToString() ?? string.Empty,
                    OwnerId = c.Owneruserid,
                    OwnerName = NameOf(c.Owneruserid)
                }).ToList(),
                DoneChildren = children.Count(c => statuses.TryGetValue(c.Ticketstatusid, out var s) && s.Category == TicketStatusCategory.Done),
                ChildTypes = childTypes,
                Files = files,
                Comments = comments,
                History = History(ticket, scene, types, statuses, priorities, sprints, NameOf),
                Mentions = mentioned,
                Mentionable = mentionable,
                TypeId = ticket.Tickettypeid,
                TypeOptions = rights.May(TicketPermissions.Edit) ? TypesOf(projectId, types, type.Kind) : [],
                Labels = labelNames,
                LabelOptions = rights.May(TicketPermissions.Edit) ? labelRepository.Where(l => l.Projectid == projectId && !l.Isdeleted).Select(l => l.Name).OrderBy(n => n).ToList() : [],
                Links = links,
                LinkTypes = rights.May(TicketPermissions.Link) ? linkTypeRepository.Where(l => !l.Isdeleted).OrderBy(l => l.Outwardname)
                    .Select(l => new TicketLinkTypeOptionDto { Id = l.Id, Outward = l.Outwardname, Inward = l.Inwardname }).ToList() : [],
                Watchers = watchers.Select(w => new PersonOptionDto { Id = w.Id, Name = PersonName.Of(w) }).OrderBy(w => w.Name).ToList(),
                Watching = watchers.Any(w => w.Id == user.Id),
                EstimateMinutes = ticket.Estimateminutes,
                Estimate = ticket.Estimateminutes is int estimate ? TicketValues.Duration(estimate) : null,
                SpentMinutes = spent,
                Spent = spent > 0 ? TicketValues.Duration(spent) : null,
                // As a person set it, else the estimate less the time logged.
                Remaining = ticket.Remainingminutes is int left ? (left > 0 ? TicketValues.Duration(left) : Text.Of("tickets.none"))
                    : ticket.Estimateminutes is int estimated ? (estimated > spent ? TicketValues.Duration(estimated - spent) : Text.Of("tickets.none")) : null,
                Worklogs = logs.Select(w => new TicketWorklogDto
                {
                    Id = w.Id, UserId = w.Userid, UserName = NameOf(w.Userid) ?? string.Empty, StartedAt = w.Startedat, Minutes = w.Minutes,
                    Duration = TicketValues.Duration(w.Minutes), Note = w.Note, CanRemove = MayRemove(rights, w.Userid == user.Id, TicketPermissions.WorklogDeleteOwn, TicketPermissions.WorklogDeleteAll)
                }).ToList(),
                Fields = fieldsHere,
                Processes = processes,
                Development = development.OfTicket(ticketId),
                Startable = startable,
                ResolutionId = ticket.Ticketresolutionid,
                Resolution = resolutionList.FirstOrDefault(r => r.Id == ticket.Ticketresolutionid)?.Name,
                ResolvedAt = resolvedAt,
                Resolutions = rights.May(TicketPermissions.Transition) ? resolutionList.Where(r => !r.Isdeleted).Select(r => new TicketOptionDto { Id = r.Id, Name = r.Name }).ToList() : [],
                StartDate = ticket.Startdate?.ToString(TicketColumns.DayFormat, CultureInfo.InvariantCulture),
                IsFlagged = ticket.Isflagged,
                RemainingMinutes = ticket.Remainingminutes,
                Environment = ticket.Environment,
                FixVersions = VersionsOf(TicketVersionKinds.Fix),
                AffectsVersions = VersionsOf(TicketVersionKinds.Affects),
                VersionOptions = rights.May(TicketPermissions.Edit) ? versionRows.Where(v => !v.Isarchived).Select(VersionOf).ToList() : [],
                Components = componentRows.Where(c => ticketComponents.Contains(c.Id)).Select(c => new TicketOptionDto { Id = c.Id, Name = c.Name }).ToList(),
                ComponentOptions = rights.May(TicketPermissions.Edit) ? componentRows.Select(c => new TicketOptionDto { Id = c.Id, Name = c.Name }).ToList() : [],
                Votes = voters.Count,
                Voted = voters.Contains(user.Id),
                WebLinks = webLinks,
                ReactionChoices = [.. MessageText.Palette]
            };
        }

        // The sprints a ticket may be put in: the open ones (the running one first) - and the closed one it is in, to show it.
        private static List<SprintOptionDto> SprintOptions(IEnumerable<ProjectSprint> sprints, Guid? current = null) =>
            SprintRules.InOrder(sprints.Where(s => s.Id == current || SprintRules.StateOf(s) != SprintState.Closed))
                .Select(s => new SprintOptionDto { Id = s.Id, Name = s.Name, State = SprintRules.StateOf(s).ToString() })
                .ToList();

        private async Task<List<TicketOptionDto>> PrioritiesAsync() => Options(await priorityRepository.GetAllAsync());

        private static List<TicketOptionDto> Options(IEnumerable<TicketPriority> priorities) =>
            priorities.Where(p => !p.Isdeleted).OrderBy(p => p.Sortorder).ThenBy(p => p.Name)
                .Select(p => new TicketOptionDto { Id = p.Id, Name = p.Name }).ToList();

        // The people a ticket of the project may be given to.
        private async Task<List<PersonOptionDto>> WorkersAsync(Grants grants, Project project) =>
            projectAccess.WorkersOf(grants, project, await userRepository.GetAllAsync())
                .Select(u => new PersonOptionDto { Id = u.Id, Name = PersonName.Of(u) }).ToList();

        // The types a ticket may change to: the project's types of the same kind.
        private List<TicketTypeOptionDto> TypesOf(Guid projectId, Dictionary<Guid, TicketType> types, TicketTypeKind kind)
        {
            var used = projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(projectId)).Select(t => t.Tickettypeid).ToList();
            return types.Values.Where(t => used.Contains(t.Id) && !t.Isdeleted && t.Kind == kind).OrderBy(t => t.Sortorder).ThenBy(t => t.Name)
                .Select(t => new TicketTypeOptionDto { Id = t.Id, Name = t.Name, Kind = t.Kind.ToString() }).ToList();
        }

        // The project's custom fields (of one type, or of all), each with the types it is required on; with a ticket,
        // its values (raw and shown). One field per row; Required is for the type asked about.
        private List<(TicketFieldDto Field, List<Guid> RequiredOn)> FieldsOf(Guid projectId, Guid? typeId, Guid? ticketId)
        {
            var onTypes = typeFieldRepository.Where(f => f.Ticketsetupid == setups.SetupIdOf(projectId) && (typeId == null || f.Tickettypeid == typeId)).ToList();
            var ids = onTypes.Select(f => f.Ticketfieldid).Distinct().ToList();
            var fields = fieldRepository.Where(f => ids.Contains(f.Id) && !f.Isdeleted).ToList();
            var options = optionRepository.Where(o => ids.Contains(o.Ticketfieldid)).ToList();
            var values = ticketId is Guid id ? valueRepository.Where(v => v.Projectticketid == id).ToList() : [];
            return fields
                .Select(f =>
                {
                    var rows = onTypes.Where(t => t.Ticketfieldid == f.Id).ToList();
                    var raw = TicketValues.Raw(values.FirstOrDefault(v => v.Ticketfieldid == f.Id), f.Datatype);
                    var dto = new TicketFieldDto
                    {
                        Id = f.Id,
                        Name = f.Name,
                        Type = f.Datatype.ToString(),
                        Required = rows.Any(r => r.Isrequired && r.Tickettypeid == typeId),
                        Value = raw,
                        Shown = ShownValue(f.Datatype, raw, options),
                        Options = options.Where(o => o.Ticketfieldid == f.Id && (!o.Isdeleted || o.Id.ToString() == raw)).OrderBy(o => o.Sortorder)
                            .Select(o => new TicketOptionDto { Id = o.Id, Name = o.Name }).ToList()
                    };
                    return (Field: dto, RequiredOn: rows.Where(r => r.Isrequired).Select(r => r.Tickettypeid).ToList(), Order: rows.Min(r => r.Sortorder));
                })
                .OrderBy(f => f.Order).ThenBy(f => f.Field.Name)
                .Select(f => (f.Field, f.RequiredOn)).ToList();
        }

        // A custom value as people read it (a person's name is filled in by the caller, who has the names).
        private static string? ShownValue(TicketFieldType type, string? raw, IEnumerable<TicketFieldOption> options) => raw is null ? null : type switch
        {
            TicketFieldType.Option => options.FirstOrDefault(o => o.Id.ToString() == raw)?.Name ?? Text.Of("tickets.removedChoice"),
            TicketFieldType.Bool => raw == "true" ? Text.Of("audit.yes") : Text.Of("audit.no"),
            TicketFieldType.Date => DateTime.TryParseExact(raw, TicketColumns.DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? day.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : raw,
            _ => raw
        };

        // ---- History -------------------------------------------------------------------------

        // The newest change first. A change keeps only what it replaced, so the value it set is read from what comes
        // after it: walking back from the ticket as it is now, a column's "to" is its value so far, its "from" the kept one.
        // A project the caller may not browse (a moved ticket's former one) is not named, nor the key of a parent left there.
        private List<TicketHistoryDto> History(ProjectTicket ticket, Scene scene, Dictionary<Guid, TicketType> types,
            Dictionary<Guid, TicketStatus> statuses, List<TicketPriority> priorities, List<ProjectSprint> sprints, Func<Guid?, string?> personName)
        {
            var ticketId = ticket.Id;
            var changes = changeRepository.Where(c => c.Projectticketid == ticketId)
                .OrderByDescending(c => c.Number)
                .Select(c => new { c.Actorid, c.Createdat, c.Oldstatusid, Items = c.Items.Select(i => new { i.Field, i.Oldvalue }).ToList() })
                .ToList();

            // The tickets a parent value names (now or once), by their number.
            var parentIds = changes.SelectMany(c => c.Items).Where(i => i.Field == TicketColumns.Parent).Select(i => i.Oldvalue)
                .Append(ticket.Parentticketid?.ToString())
                .Select(v => Guid.TryParse(v, out var id) ? id : (Guid?)null).Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();
            var parents = parentIds.Count == 0 ? [] : ticketRepository.Where(t => parentIds.Contains(t.Id)).Select(t => new { t.Id, t.Number, t.Projectid }).ToList();
            // The projects it was in (and is in now, when it moved), as the caller may see them.
            var projectIds = changes.SelectMany(c => c.Items).Where(i => i.Field == TicketColumns.Project)
                .Select(i => Guid.TryParse(i.Oldvalue, out var former) ? former : Guid.Empty).ToList();
            if (projectIds.Count > 0)
                projectIds.Add(ticket.Projectid);
            var seen = Browsable(scene, projectIds.Concat(parents.Select(p => p.Projectid)));
            var parentKeys = parents.ToDictionary(t => t.Id, t => seen.TryGetValue(t.Projectid, out var there) ? TicketKeys.Of(there.Code, t.Number) : Text.Of("tickets.otherProjectTicket"));

            var resolutionNames = resolutionRepository.Where(r => true).Select(r => new { r.Id, r.Name }).ToList().ToDictionary(r => r.Id, r => r.Name);
            string? Shown(string column, string? value)
            {
                if (value is null)
                    return null;
                var id = Guid.TryParse(value, out var parsed) ? parsed : (Guid?)null;
                return column switch
                {
                    TicketColumns.Type => id is Guid t && types.TryGetValue(t, out var type) ? type.Name : null,
                    TicketColumns.Priority => priorities.FirstOrDefault(p => p.Id == id)?.Name,
                    TicketColumns.Parent => id is Guid p && parentKeys.TryGetValue(p, out var parentKey) ? parentKey : null,
                    TicketColumns.Project => id is Guid moved && seen.TryGetValue(moved, out var shownProject) ? shownProject.Name : Text.Of("tickets.anotherProject"),
                    TicketColumns.Owner => personName(id),
                    // A sprint that was removed since (only one that never started can be) has no name left.
                    TicketColumns.Sprint => sprints.FirstOrDefault(s => s.Id == id)?.Name ?? Text.Of("tickets.removedSprint"),
                    TicketColumns.DueDate => DateTime.TryParseExact(value, TicketColumns.DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                        ? day.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : value,
                    TicketColumns.Deleted => value == "1" ? Text.Of("audit.yes") : Text.Of("audit.no"),
                    TicketColumns.Estimate => int.TryParse(value, out var minutes) ? TicketValues.Duration(minutes) : value,
                    TicketColumns.Resolution => id is Guid r ? resolutionNames.GetValueOrDefault(r) ?? Text.Of("tickets.removedResolution") : value,
                    TicketColumns.StartDate => DateTime.TryParseExact(value, TicketColumns.DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)
                        ? start.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : value,
                    TicketColumns.Flagged => value == "1" ? Text.Of("audit.yes") : Text.Of("audit.no"),
                    TicketColumns.Remaining => int.TryParse(value, out var left) ? (left > 0 ? TicketValues.Duration(left) : Text.Of("tickets.none")) : value,
                    _ => value
                };
            }
            string StatusName(Guid? id) => id is Guid s && statuses.TryGetValue(s, out var status) ? status.Name : "—";

            // A custom field's change is kept under the field's Id: its name, and its values as people read them.
            var fieldIds = changes.SelectMany(c => c.Items).Select(i => Guid.TryParse(i.Field, out var f) ? f : (Guid?)null).Where(f => f is not null).Select(f => f!.Value).Distinct().ToList();
            var fields = fieldIds.Count == 0 ? new Dictionary<Guid, TicketField>() : fieldRepository.Where(f => fieldIds.Contains(f.Id)).ToList().ToDictionary(f => f.Id);
            var options = fieldIds.Count == 0 ? [] : optionRepository.Where(o => fieldIds.Contains(o.Ticketfieldid)).ToList();
            string? FieldShown(Guid fieldId, string? raw) => fields.TryGetValue(fieldId, out var f)
                ? f.Datatype == TicketFieldType.User ? (Guid.TryParse(raw, out var person) ? personName(person) : null) : ShownValue(f.Datatype, raw, options)
                : raw;

            var now = TicketColumns.Snapshot(ticket);
            var ticketValues = valueRepository.Where(v => v.Projectticketid == ticketId).ToList();
            foreach (var field in fields.Values)
                now[field.Id.ToString()] = TicketValues.Raw(ticketValues.FirstOrDefault(v => v.Ticketfieldid == field.Id), field.Datatype);
            Guid? statusNow = ticket.Ticketstatusid;
            var history = new List<TicketHistoryDto>();
            foreach (var change in changes)
            {
                var items = new List<TicketHistoryItemDto>();
                if (change.Oldstatusid is Guid left)
                {
                    items.Add(new TicketHistoryItemDto { Field = Text.Of("tickets.columnStatus"), From = StatusName(left), To = StatusName(statusNow) });
                    statusNow = left;
                }
                foreach (var item in change.Items.OrderBy(i => TicketColumns.LabelOf(i.Field)))
                {
                    if (Guid.TryParse(item.Field, out var fieldId))
                    {
                        items.Add(new TicketHistoryItemDto
                        {
                            Field = fields.TryGetValue(fieldId, out var f) ? f.Name : Text.Of("tickets.removedField"),
                            From = FieldShown(fieldId, item.Oldvalue),
                            To = FieldShown(fieldId, now.GetValueOrDefault(item.Field))
                        });
                        now[item.Field] = item.Oldvalue;
                        continue;
                    }
                    var longText = item.Field is TicketColumns.Description or TicketColumns.Environment;
                    items.Add(new TicketHistoryItemDto
                    {
                        Field = TicketColumns.LabelOf(item.Field),
                        From = longText ? null : Shown(item.Field, item.Oldvalue),
                        To = longText ? null : Shown(item.Field, now.GetValueOrDefault(item.Field)),
                        TextOnly = longText
                    });
                    now[item.Field] = item.Oldvalue;
                }
                history.Add(new TicketHistoryDto { At = change.Createdat, Who = personName(change.Actorid) ?? Text.Of("tickets.system"), Items = items });
            }
            history.Add(new TicketHistoryDto { At = ticket.Createdat, Who = personName(ticket.Reporteruserid) ?? string.Empty, Opened = true });
            return history;
        }
    }
}
