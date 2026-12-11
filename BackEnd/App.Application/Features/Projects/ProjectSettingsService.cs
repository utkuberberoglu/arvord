using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Features.Processes;
using App.Application.Texts;
using App.Domain.Entities;
using System.Net;
using PersonOptionDto = App.Application.Features.Designer.PersonOptionDto;

namespace App.Application.Features.Projects
{
    /// <summary>A ticket type in the project's settings: whether the project uses it and how many tickets it has there.</summary>
    public record SettingsTypeDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public bool Enabled { get; set; }
        /// <summary>The workflow its tickets follow here (2026-12-10: each type its own, as in Jira; null: not used here).</summary>
        public Guid? WorkflowId { get; set; }
        /// <summary>The project's tickets of this type (not removed ones).</summary>
        public int Tickets { get; set; }
        /// <summary>The custom fields its tickets have here, in order.</summary>
        public List<SettingsTypeFieldDto> Fields { get; set; } = new();
    }

    /// <summary>A custom field on a type in the project, and whether a new ticket must fill it.</summary>
    public record SettingsTypeFieldDto
    {
        public Guid FieldId { get; set; }
        public bool Required { get; set; }
    }

    /// <summary>A custom field of the company's list (made in Administration), to put on a type.</summary>
    public record SettingsFieldDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
    }

    /// <summary>
    /// A status of the company's list (a workflow chooses from them; made in Administration, or by an administrator from a workflow
    /// editor). IsPassive: no ticket moves into it and no workflow takes it anew.
    /// </summary>
    public record SettingsStatusDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>ToDo, InProgress or Done.</summary>
        public string Category { get; set; } = string.Empty;
        public bool IsDeleted { get; set; }
        public bool IsPassive { get; set; }

        public static SettingsStatusDto Of(TicketStatus s) =>
            new() { Id = s.Id, Name = s.Name, Category = s.Category.ToString(), IsDeleted = s.Isdeleted, IsPassive = s.Ispassive };
    }

    /// <summary>A workflow's move: from a status (null: any status) to one, what its button says, and who may take it.</summary>
    public record SettingsMoveDto
    {
        public Guid? FromStatusId { get; set; }
        public Guid ToStatusId { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>Who may take it (2026-12-10; none: whoever may move tickets in the project).</summary>
        public List<FlowAssigneeDto> Who { get; set; } = new();

        /// <summary>The one mapping of a move for both editors (a project's, Administration's templates).</summary>
        public static SettingsMoveDto Of(TicketWorkflowTransition move, MoveWho who) =>
            new() { FromStatusId = move.Fromstatusid, ToStatusId = move.Tostatusid, Name = move.Name, Who = who.Of(move) };
    }

    /// <summary>Where a status's box sits in the workflow's drawing (one placed by hand).</summary>
    public record SettingsPlaceDto
    {
        public Guid StatusId { get; set; }
        public int X { get; set; }
        public int Y { get; set; }

        public static SettingsPlaceDto Of(TicketWorkflowPlace place) => new() { StatusId = place.Ticketstatusid, X = place.X, Y = place.Y };
    }

    /// <summary>A workflow as the editor shows it (a project's own, or a template).</summary>
    public record SettingsWorkflowDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public Guid InitialStatusId { get; set; }
        public List<SettingsMoveDto> Moves { get; set; } = new();
        /// <summary>Where its statuses' boxes sit (the ones placed by hand; the others are placed by the drawing).</summary>
        public List<SettingsPlaceDto> Places { get; set; } = new();
        /// <summary>The ticket types that follow it.</summary>
        public List<string> Types { get; set; } = new();
        /// <summary>How many tickets are in each of its statuses (a status with tickets cannot leave it).</summary>
        public Dictionary<Guid, int> Tickets { get; set; } = new();
    }

    /// <summary>A board column, left to right, and the statuses shown in it.</summary>
    public record SettingsColumnDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<Guid> StatusIds { get; set; } = new();
        public int? WipLimit { get; set; }
    }

    /// <summary>Who may see, work in or administer the project, in one line (changed on the Permissions page).</summary>
    public record SettingsAccessDto
    {
        public string Code { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        /// <summary>The project has its own rule; false: it follows the default project access.</summary>
        public bool OwnRule { get; set; }
        /// <summary>"Everyone, except Interns" / "Nobody named".</summary>
        public string Summary { get; set; } = string.Empty;
    }

    /// <summary>The Settings screen of a project.</summary>
    public record ProjectSettingsDto
    {
        public ProjectHeaderDto Project { get; set; } = new();
        public Guid LeadUserId { get; set; }
        /// <summary>The codes it had before (old keys and links with them still open its tickets).</summary>
        public List<string> FormerCodes { get; set; } = new();
        public List<PersonOptionDto> People { get; set; } = new();
        public List<SettingsTypeDto> Types { get; set; } = new();
        /// <summary>The company's custom fields (a type chooses from them).</summary>
        public List<SettingsFieldDto> Fields { get; set; } = new();
        public List<SettingsWorkflowDto> Workflows { get; set; } = new();
        /// <summary>What a move's "who" may take: people, positions, departments.</summary>
        public List<FlowAssigneeDto> WhoChoices { get; set; } = new();
        /// <summary>The company's statuses (a workflow chooses from them).</summary>
        public List<SettingsStatusDto> Statuses { get; set; } = new();
        /// <summary>Whether the caller may make a new status from the workflow editor (an administrator: the statuses are the company's).</summary>
        public bool CanAddStatus { get; set; }
        public List<SettingsColumnDto> Columns { get; set; } = new();
        /// <summary>The project's statuses (its workflows'), to do → done: what the board places.</summary>
        public List<Guid> BoardStatusIds { get; set; } = new();
        /// <summary>The project's statuses no column shows: their tickets are not on the board.</summary>
        public List<Guid> HiddenStatusIds { get; set; } = new();
        public List<SettingsAccessDto> Access { get; set; } = new();
        /// <summary>What it is about (2026-11-06).</summary>
        public string? Description { get; set; }
        /// <summary>Its category (null: none) and the ones to choose from.</summary>
        public Guid? CategoryId { get; set; }
        public List<TicketOptionDto> Categories { get; set; } = new();
        /// <summary>The colours a project may take (ProjectTones); its own is Project.Tone.</summary>
        public List<string> Tones { get; set; } = new();
        /// <summary>Every feature a project can turn on, in order (its own are Project.Features).</summary>
        public List<string> AllFeatures { get; set; } = new();
        /// <summary>Whether the caller may archive the project or bring it back (they administer it).</summary>
        public bool CanArchive { get; set; }
        /// <summary>The company setup it shares (null: an independent project, its own setup).</summary>
        public string? SetupName { get; set; }
    }

    /// <summary>The project's details: everything is given (an empty description or category clears it).</summary>
    public record SaveProjectRequest(string? Name, string? Code, Guid? LeadUserId, string? Description = null, Guid? CategoryId = null, string? Tone = null);
    /// <summary>The features the project turns on, by name (Backlog, Sprints, Estimation); the rest are off.</summary>
    public record SaveFeaturesRequest(List<string>? Features);
    public record SetArchivedRequest(bool Archived);
    public record SaveProjectTypesRequest(List<Guid>? TypeIds);
    /// <summary>The project's own workflow a type's tickets follow from now on.</summary>
    public record SetTypeWorkflowRequest(Guid? WorkflowId);
    public record TypeFieldRequest(Guid FieldId, bool Required);
    /// <summary>A type's custom fields in the project, in order (a field taken off keeps its values, unseen).</summary>
    public record SaveTypeFieldsRequest(List<TypeFieldRequest>? Fields);
    /// <summary>A column as the board card sends it: an existing one by its Id (null: a new one), its name and its statuses.</summary>
    /// <summary>A board column as saved: WipLimit - how many cards it should hold at most (1 to 999; null: no limit).</summary>
    public record BoardColumnRequest(Guid? Id, string? Name, List<Guid>? StatusIds, int? WipLimit = null);
    public record SaveBoardRequest(List<BoardColumnRequest>? Columns);

    public record ProjectDeletedDto
    {
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>
    /// A project's Settings screen (user decision 2026-10-30): its name, code and lead, deleting it, its ticket types,
    /// its own workflows and its board. Only someone who administers the project (ProjectAccess). Who may see, work in
    /// and administer it is shown in one line here and changed on the Permissions page (the product's one place for
    /// permissions). The rules: a code is free (now and before; TicketKeys, ProjectAccess) and the old one is kept; a
    /// type with tickets stays; a board has at least one column and a status is in one column at most; a workflow's
    /// rules are TicketWorkflowBook's. Every write answers with the current settings.
    /// </summary>
    public interface IProjectSettingsService
    {
        Task<ServiceResult<ProjectSettingsDto>> GetAsync(string? code);
        Task<ServiceResult<ProjectSettingsDto>> SaveProjectAsync(string? code, SaveProjectRequest request);
        Task<ServiceResult<ProjectDeletedDto>> DeleteAsync(string? code);
        Task<ServiceResult<ProjectSettingsDto>> SaveTypesAsync(string? code, SaveProjectTypesRequest request);
        Task<ServiceResult<ProjectSettingsDto>> SaveTypeFieldsAsync(string? code, Guid typeId, SaveTypeFieldsRequest request);
        Task<ServiceResult<ProjectSettingsDto>> SaveBoardAsync(string? code, SaveBoardRequest request);
        Task<ServiceResult<ProjectSettingsDto>> SaveWorkflowAsync(string? code, Guid workflowId, SaveWorkflowRequest request);

        /// <summary>A new workflow of the project's own (an independent project): it starts in the first "to do" status, no type follows it yet.</summary>
        Task<ServiceResult<ProjectSettingsDto>> AddWorkflowAsync(string? code, NewTemplateRequest request);

        /// <summary>Removes a workflow of the project's own that no type follows.</summary>
        Task<ServiceResult<ProjectSettingsDto>> DeleteWorkflowAsync(string? code, Guid workflowId);

        /// <summary>A type's tickets follow another of the project's own workflows - one that has every status they are in.</summary>
        Task<ServiceResult<ProjectSettingsDto>> SetTypeWorkflowAsync(string? code, Guid typeId, SetTypeWorkflowRequest request);
        Task<ServiceResult<ProjectSettingsDto>> SaveFeaturesAsync(string? code, SaveFeaturesRequest request);
        Task<ServiceResult<ProjectSettingsDto>> SetArchivedAsync(string? code, SetArchivedRequest request);
    }

    public sealed class ProjectSettingsService(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        IAssigneeResolver assigneeResolver,
        ITicketWorkflowBook workflowBook,
        IUserRepository userRepository,
        IGenericRepository<Project> projectRepository,
        IGenericRepository<ProjectFormerCode> formerCodeRepository,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<TicketSetupType> projectTypeRepository,
        IProjectSetup setups,
        IGenericRepository<ProjectBoardColumn> columnRepository,
        IGenericRepository<ProjectBoardColumnStatus> columnStatusRepository,
        IGenericRepository<TicketType> typeRepository,
        IGenericRepository<TicketStatus> statusRepository,
        IGenericRepository<TicketWorkflow> workflowRepository,
        IGenericRepository<TicketWorkflowTransition> transitionRepository,
        IGenericRepository<TicketField> fieldRepository,
        IGenericRepository<TicketSetupField> typeFieldRepository,
        IProcessDataStore dataStore,
        IAppLocks locks,
        ITicketNews news,
        IGenericRepository<ProjectCategory> categoryRepository,
        IGenericRepository<ProjectFeature> featureRepository,
        IGenericRepository<ProjectSprint> sprintRepository,
        IGenericRepository<TicketSetup> setupNames,
        IUnitOfWork unitOfWork,
        ITicketMoveRights moveRights,
        IGenericRepository<TicketWorkflowPlace> placeRepository) : IProjectSettingsService
    {
        public async Task<ServiceResult<ProjectSettingsDto>> GetAsync(string? code)
        {
            var (project, rights, problem) = await OpenAsync(code, archived: true); // an archived project's settings show what to bring back
            return problem is not null ? Fail(problem.Message, problem.Status) : ServiceResult<ProjectSettingsDto>.Success(await BuildAsync(project!, rights));
        }

        public async Task<ServiceResult<ProjectSettingsDto>> SaveProjectAsync(string? code, SaveProjectRequest request)
        {
            var (found, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return Fail(problem.Message, problem.Status);
            var name = request.Name?.Trim() ?? string.Empty;
            if (name.Length == 0)
                return Fail(Text.Of("projects.nameProject"));
            if (name.Length > 200)
                return Fail(Text.Of("projects.nameTooLong"));
            var projectId = found!.Id;
            if (await projectRepository.AnyAsync(p => p.Id != projectId && p.Name == name && !p.Isdeleted))
                return Fail(Text.Of("projects.nameTaken", new { name }));
            var lead = request.LeadUserId is Guid leadId ? await userRepository.GetByIdAsync(leadId) : null;
            if (lead is null || lead.Isdeleted)
                return Fail(Text.Of("projects.chooseLead"));
            var newCode = TicketKeys.NormalizeCode(request.Code);
            if (TicketKeys.CodeProblem(newCode) is { } codeProblem)
                return Fail(codeProblem);
            var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            if (description?.Length > 2000)
                return Fail(Text.Of("projects.descriptionTooLong"));
            if (request.CategoryId is Guid categoryId && await categoryRepository.GetByIdAsync(categoryId) is not { Isdeleted: false })
                return Fail(Text.Of("projects.categoryNotFound"));
            if (!ProjectTones.TryRead(request.Tone, out var tone))
                return Fail(Text.Of("projects.chooseColour"));

            await using var transaction = await dataStore.BeginAsync();
            var project = (await projectRepository.GetByIdAsync(projectId))!;
            if (newCode != project.Code)
            {
                await locks.TakeAsync(TicketBook.CodesLock); // checked free and taken as one step
                if (await projectAccess.IsCodeTakenAsync(newCode, projectId))
                    return Fail(ProjectsService.CodeTaken(newCode));
                // Its own former code comes back: that row goes. The code it leaves is kept, so old keys and links still open.
                if (formerCodeRepository.Where(f => f.Code == newCode).FirstOrDefault() is { } back)
                    formerCodeRepository.Delete(back);
                await formerCodeRepository.AddAsync(new ProjectFormerCode { Code = project.Code, Projectid = projectId, Createdat = DateTime.UtcNow });
                project.Code = newCode;
            }
            project.Name = name;
            project.Leaduserid = lead.Id;
            project.Description = description;
            project.Projectcategoryid = request.CategoryId;
            project.Tone = tone;
            projectRepository.Update(project);
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            await news.ChangedAsync(project.Id);
            return ServiceResult<ProjectSettingsDto>.Success(await BuildAsync(project, rights));
        }

        public async Task<ServiceResult<ProjectDeletedDto>> DeleteAsync(string? code)
        {
            var (found, _, problem) = await OpenAsync(code);
            if (problem is not null)
                return ServiceResult<ProjectDeletedDto>.Fail(problem.Message, problem.Status);
            // Soft: the project leaves every list; its tickets, history and code stay (a code is never given again).
            var project = (await projectRepository.GetByIdAsync(found!.Id))!;
            project.Isdeleted = true;
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<ProjectDeletedDto>.Success(new ProjectDeletedDto { Name = project.Name });
        }

        public async Task<ServiceResult<ProjectSettingsDto>> SaveTypesAsync(string? code, SaveProjectTypesRequest request)
        {
            var (project, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return Fail(problem.Message, problem.Status);
            if (!ProjectKinds.IsIndependent(project!))
                return Fail(ProjectKinds.Shared, HttpStatusCode.Conflict);
            var wanted = (request.TypeIds ?? []).Distinct().ToList();
            if (wanted.Count == 0)
                return Fail(Text.Of("projects.atLeastOneType"));
            var projectId = project!.Id;
            var types = (await typeRepository.GetAllAsync()).ToDictionary(t => t.Id);

            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(TicketBook.ProjectLock(projectId));
            var used = projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(projectId)).ToList();
            foreach (var off in used.Where(u => !wanted.Contains(u.Tickettypeid)))
            {
                var typeId = off.Tickettypeid;
                if (await ticketRepository.AnyAsync(t => t.Projectid == projectId && t.Tickettypeid == typeId))
                    return Fail(Text.Of("projects.typeHasTickets", new { type = types.GetValueOrDefault(typeId)?.Name ?? Text.Of("projects.thisType") }));
                foreach (var field in typeFieldRepository.Where(f => f.Ticketsetupid == setups.SetupIdOf(projectId) && f.Tickettypeid == typeId).ToList())
                    typeFieldRepository.Delete(field);
                projectTypeRepository.Delete(off);
            }
            var added = wanted.Where(id => used.All(u => u.Tickettypeid != id)).ToList();
            if (added.Count > 0)
            {
                if (added.Any(id => !types.TryGetValue(id, out var type) || type.Isdeleted))
                    return Fail(Text.Of("projects.chosenTypeNotFound"));
                // A type the project starts using follows the workflow most of its types follow (the project's own).
                var flow = used.GroupBy(u => u.Ticketworkflowid).OrderByDescending(g => g.Count()).Select(g => (Guid?)g.Key).FirstOrDefault()
                    ?? workflowRepository.Where(w => w.Projectid == projectId && !w.Isdeleted).Select(w => (Guid?)w.Id).FirstOrDefault();
                if (flow is not Guid flowId)
                    return Fail(Text.Of("projects.noOwnWorkflow"));
                foreach (var id in added)
                    await projectTypeRepository.AddAsync(new TicketSetupType { Ticketsetupid = setups.SetupIdOf(projectId), Tickettypeid = id, Ticketworkflowid = flowId, Createdat = DateTime.UtcNow });
            }
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            await news.ChangedAsync(project.Id);
            return ServiceResult<ProjectSettingsDto>.Success(await BuildAsync(project, rights));
        }

        public async Task<ServiceResult<ProjectSettingsDto>> SaveTypeFieldsAsync(string? code, Guid typeId, SaveTypeFieldsRequest request)
        {
            var (project, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return Fail(problem.Message, problem.Status);
            if (!ProjectKinds.IsIndependent(project!))
                return Fail(ProjectKinds.Shared, HttpStatusCode.Conflict);
            var projectId = project!.Id;
            if (!await projectTypeRepository.AnyAsync(t => t.Ticketsetupid == setups.SetupIdOf(projectId) && t.Tickettypeid == typeId))
                return Fail(Text.Of("projects.typeNotUsed"));
            var wanted = (request.Fields ?? []).GroupBy(f => f.FieldId).Select(g => g.First()).ToList();
            var wantedIds = wanted.Select(f => f.FieldId).ToList();
            var fields = fieldRepository.Where(f => wantedIds.Contains(f.Id)).ToList();
            if (wanted.Any(w => fields.All(f => f.Id != w.FieldId || f.Isdeleted)))
                return Fail(Text.Of("projects.chosenFieldNotFound"));

            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(TicketBook.ProjectLock(projectId));
            var now = typeFieldRepository.Where(f => f.Ticketsetupid == setups.SetupIdOf(projectId) && f.Tickettypeid == typeId).ToList();
            foreach (var gone in now.Where(n => !wantedIds.Contains(n.Ticketfieldid)))
                typeFieldRepository.Delete(gone);
            for (var i = 0; i < wanted.Count; i++)
            {
                var (fieldId, required) = (wanted[i].FieldId, wanted[i].Required);
                if (now.FirstOrDefault(n => n.Ticketfieldid == fieldId) is { } kept)
                {
                    if (kept.Isrequired == required && kept.Sortorder == i)
                        continue;
                    kept.Isrequired = required;
                    kept.Sortorder = i;
                    typeFieldRepository.Update(kept);
                }
                else
                    await typeFieldRepository.AddAsync(new TicketSetupField
                    {
                        Ticketsetupid = setups.SetupIdOf(projectId), Tickettypeid = typeId, Ticketfieldid = fieldId, Isrequired = required, Sortorder = i, Createdat = DateTime.UtcNow
                    });
            }
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            await news.ChangedAsync(project.Id);
            return ServiceResult<ProjectSettingsDto>.Success(await BuildAsync(project, rights));
        }

        public async Task<ServiceResult<ProjectSettingsDto>> SaveBoardAsync(string? code, SaveBoardRequest request)
        {
            var (project, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return Fail(problem.Message, problem.Status);
            var asked = request.Columns ?? [];
            if (asked.Count == 0)
                return Fail(Text.Of("projects.boardOneColumn"));
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var column in asked)
            {
                var name = column.Name?.Trim() ?? string.Empty;
                if (name.Length == 0)
                    return Fail(Text.Of("projects.nameColumns"));
                if (name.Length > 100)
                    return Fail(Text.Of("projects.columnNameTooLong"));
                if (!names.Add(name))
                    return Fail(Text.Of("projects.columnNameTwice", new { name }));
            }
            var projectId = project!.Id;
            var projectStatuses = StatusesOf(projectId).ToHashSet();
            var placed = asked.SelectMany(c => c.StatusIds ?? []).ToList();
            if (placed.Any(s => !projectStatuses.Contains(s)))
                return Fail(Text.Of("projects.statusNotInWorkflows"));
            if (placed.Count != placed.Distinct().Count())
                return Fail(Text.Of("projects.statusOneColumn"));

            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(TicketBook.ProjectLock(projectId));
            var columns = columnRepository.Where(c => c.Projectid == projectId).ToList();
            var mapping = columnStatusRepository.Where(m => m.Projectid == projectId).ToList();
            if (asked.Any(c => c.Id is Guid id && columns.All(x => x.Id != id)))
                return Fail(Text.Of("projects.columnGone"), HttpStatusCode.Conflict);

            // The columns as asked (new ones get their Id), then each status's row: kept, moved, added or gone.
            var now = DateTime.UtcNow;
            var columnOf = new Dictionary<Guid, Guid>();
            for (var i = 0; i < asked.Count; i++)
            {
                var column = asked[i];
                var name = column.Name!.Trim();
                if (column.WipLimit is int limit && (limit < 1 || limit > BoardLayout.MostLimit))
                    return Fail(Text.Of("projects.columnLimit", new { max = BoardLayout.MostLimit }));
                var row = column.Id is Guid id ? columns.First(x => x.Id == id) : null;
                if (row is null)
                {
                    row = new ProjectBoardColumn { Id = Guid.NewGuid(), Projectid = projectId, Name = name, Sortorder = i + 1, Wiplimit = column.WipLimit, Createdat = now };
                    await columnRepository.AddAsync(row);
                }
                else if (row.Name != name || row.Sortorder != i + 1 || row.Wiplimit != column.WipLimit)
                {
                    row.Name = name;
                    row.Sortorder = i + 1;
                    row.Wiplimit = column.WipLimit;
                    columnRepository.Update(row);
                }
                foreach (var statusId in column.StatusIds ?? [])
                    columnOf[statusId] = row.Id;
            }
            foreach (var row in mapping)
            {
                if (!columnOf.TryGetValue(row.Ticketstatusid, out var target))
                    columnStatusRepository.Delete(row); // hidden now
                else if (row.Projectboardcolumnid != target)
                {
                    row.Projectboardcolumnid = target;
                    columnStatusRepository.Update(row);
                }
            }
            foreach (var (statusId, columnId) in columnOf.Where(p => mapping.All(m => m.Ticketstatusid != p.Key)))
                await columnStatusRepository.AddAsync(new ProjectBoardColumnStatus { Projectid = projectId, Ticketstatusid = statusId, Projectboardcolumnid = columnId, Createdat = now });
            foreach (var gone in columns.Where(c => asked.All(a => a.Id != c.Id)))
                columnRepository.Delete(gone);
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            await news.ChangedAsync(project.Id);
            return ServiceResult<ProjectSettingsDto>.Success(await BuildAsync(project, rights));
        }

        public async Task<ServiceResult<ProjectSettingsDto>> SaveWorkflowAsync(string? code, Guid workflowId, SaveWorkflowRequest request)
        {
            var (project, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return Fail(problem.Message, problem.Status);
            if (!ProjectKinds.IsIndependent(project!))
                return Fail(ProjectKinds.Shared, HttpStatusCode.Conflict);
            var workflow = await workflowRepository.GetByIdAsync(workflowId);
            if (workflow is null || workflow.Isdeleted || workflow.Projectid != project!.Id)
                return Fail(Text.Of("projects.workflowNotThis"), HttpStatusCode.NotFound);
            if (await workflowBook.SaveAsync(workflow, request) is { } workflowProblem)
                return Fail(workflowProblem);
            await news.ChangedAsync(project.Id);
            return ServiceResult<ProjectSettingsDto>.Success(await BuildAsync(project, rights));
        }

        // ---- Each type its own workflow (owner, 2026-12-10, as in Jira) --------------------------------

        public async Task<ServiceResult<ProjectSettingsDto>> AddWorkflowAsync(string? code, NewTemplateRequest request)
        {
            var (project, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return Fail(problem.Message, problem.Status);
            if (!ProjectKinds.IsIndependent(project!))
                return Fail(ProjectKinds.Shared, HttpStatusCode.Conflict);
            var (_, notMade) = await workflowBook.NewAsync(request.Name, project!.Id);
            if (notMade is not null)
                return Fail(notMade);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<ProjectSettingsDto>.Success(await BuildAsync(project, rights));
        }

        public async Task<ServiceResult<ProjectSettingsDto>> DeleteWorkflowAsync(string? code, Guid workflowId)
        {
            var (project, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return Fail(problem.Message, problem.Status);
            if (!ProjectKinds.IsIndependent(project!))
                return Fail(ProjectKinds.Shared, HttpStatusCode.Conflict);
            var workflow = await workflowRepository.GetByIdAsync(workflowId);
            if (workflow is null || workflow.Isdeleted || workflow.Projectid != project!.Id)
                return Fail(Text.Of("projects.workflowNotThis"), HttpStatusCode.NotFound);
            var projectId = project.Id;
            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(TicketBook.ProjectLock(projectId));
            var following = projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(projectId) && t.Ticketworkflowid == workflowId)
                .Select(t => t.Tickettypeid).ToList();
            if (following.Count > 0)
            {
                var names = typeRepository.Where(t => following.Contains(t.Id)).Select(t => t.Name).ToList().OrderBy(n => n);
                return Fail(Text.Of("projects.workflowFollowed", new { workflow = workflow.Name, types = string.Join(", ", names) }));
            }
            workflow.Isdeleted = true;
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return ServiceResult<ProjectSettingsDto>.Success(await BuildAsync(project, rights));
        }

        public async Task<ServiceResult<ProjectSettingsDto>> SetTypeWorkflowAsync(string? code, Guid typeId, SetTypeWorkflowRequest request)
        {
            var (project, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return Fail(problem.Message, problem.Status);
            if (!ProjectKinds.IsIndependent(project!))
                return Fail(ProjectKinds.Shared, HttpStatusCode.Conflict);
            var projectId = project!.Id;
            var workflow = request.WorkflowId is Guid wanted ? await workflowRepository.GetByIdAsync(wanted) : null;
            if (workflow is null || workflow.Isdeleted || workflow.Projectid != projectId)
                return Fail(Text.Of("projects.workflowNotThis"), HttpStatusCode.NotFound);
            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(TicketBook.ProjectLock(projectId)); // no ticket of the type moves meanwhile
            var row = projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(projectId) && t.Tickettypeid == typeId).FirstOrDefault();
            if (row is null)
                return Fail(Text.Of("projects.typeNotUsed"), HttpStatusCode.NotFound);
            if (row.Ticketworkflowid == workflow.Id)
                return ServiceResult<ProjectSettingsDto>.Success(await BuildAsync(project, rights));
            // Its tickets stay where they are: every status they are in must be in the workflow they follow from now on.
            var has = TicketFlow.StatusesOf(workflow, transitionRepository.Where(t => t.Ticketworkflowid == workflow.Id).ToList()).ToHashSet();
            var stranded = ticketRepository.Where(t => t.Projectid == projectId && t.Tickettypeid == typeId && !t.Isdeleted)
                .GroupBy(t => t.Ticketstatusid).Select(g => new { Status = g.Key, Count = g.Count() }).ToList()
                .FirstOrDefault(g => !has.Contains(g.Status));
            if (stranded is not null)
            {
                var status = (await statusRepository.GetByIdAsync(stranded.Status))?.Name ?? string.Empty;
                var type = (await typeRepository.GetByIdAsync(typeId))?.Name ?? Text.Of("projects.thisType");
                return Fail(Text.Of(stranded.Count == 1 ? "projects.typeWorkflowStrandedOne" : "projects.typeWorkflowStrandedMany",
                    new { count = stranded.Count, type, status, workflow = workflow.Name }));
            }
            row.Ticketworkflowid = workflow.Id;
            projectTypeRepository.Update(row);
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            await news.ChangedAsync(projectId);
            return ServiceResult<ProjectSettingsDto>.Success(await BuildAsync(project, rights));
        }

        public async Task<ServiceResult<ProjectSettingsDto>> SaveFeaturesAsync(string? code, SaveFeaturesRequest request)
        {
            var (project, rights, problem) = await OpenAsync(code);
            if (problem is not null)
                return Fail(problem.Message, problem.Status);
            if (ProjectFeatureRules.Read(request.Features) is not { } wanted)
                return Fail(Text.Of("projects.featureNotFound"));
            var projectId = project!.Id;
            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(TicketBook.ProjectLock(projectId)); // its sprints do not start meanwhile
            var running = await sprintRepository.AnyAsync(s => s.Projectid == projectId && s.Startedat != null && s.Completedat == null);
            if (ProjectFeatureRules.Problem(wanted, running) is string cannot)
                return Fail(cannot);
            var now = featureRepository.Where(f => f.Projectid == projectId).ToList();
            foreach (var gone in now.Where(f => !wanted.Contains(f.Feature)))
                featureRepository.Delete(gone);
            foreach (var added in wanted.Where(w => now.All(f => f.Feature != w)))
                await featureRepository.AddAsync(new ProjectFeature { Projectid = projectId, Feature = added, Createdat = DateTime.UtcNow });
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            await news.ChangedAsync(projectId);
            return ServiceResult<ProjectSettingsDto>.Success(await BuildAsync(project, rights));
        }

        // Archived: read only and out of the lists (its keys still open); whoever administers it may archive it and bring it back.
        public async Task<ServiceResult<ProjectSettingsDto>> SetArchivedAsync(string? code, SetArchivedRequest request)
        {
            var (found, _, problem) = await OpenAsync(code, archived: true);
            if (problem is not null)
                return Fail(problem.Message, problem.Status);
            var project = (await projectRepository.GetByIdAsync(found!.Id))!;
            if (project.Isarchived != request.Archived)
            {
                project.Isarchived = request.Archived;
                projectRepository.Update(project);
                await unitOfWork.SaveChangesAsync();
                await news.ChangedAsync(project.Id);
            }
            var user = (await projectAccess.CallerAsync())!;
            return ServiceResult<ProjectSettingsDto>.Success(await BuildAsync(project, projectAccess.RightsOf(await permissionResolver.LoadAsync(), user, project)));
        }

        // The project and what the caller may do in it; only someone who administers it opens its settings. archived: an
        // archived project opens too (to see it, to bring it back) for whoever administers it - nothing else changes it.
        private async Task<(Project? Project, ProjectRights Rights, TicketProblem? Problem)> OpenAsync(string? code, bool archived = false)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return (null, ProjectRights.None, new(Text.Of("common.signIn"), HttpStatusCode.Forbidden));
            var project = projectAccess.Find(code);
            if (project is null)
                return (null, ProjectRights.None, new(Text.Of("common.projectNotFound"), HttpStatusCode.NotFound));
            var grants = await permissionResolver.LoadAsync();
            var rights = projectAccess.RightsOf(grants, user, project);
            if (project.Isarchived && projectAccess.MayUnarchive(grants, user, project))
                return archived ? (project, rights, null) : (project, rights, new(Text.Of("projects.archivedBringBackFirst"), HttpStatusCode.Conflict));
            return rights.CanAdmin
                ? (project, rights, null)
                : (project, rights, new(Text.Of("projects.settingsNotYours"), HttpStatusCode.Forbidden));
        }

        // The statuses of the project's workflows (what its board can show).
        private List<Guid> StatusesOf(Guid projectId)
        {
            var flowIds = projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(projectId)).Select(t => t.Ticketworkflowid).Distinct().ToList();
            var transitions = transitionRepository.Where(t => flowIds.Contains(t.Ticketworkflowid)).ToList().ToLookup(t => t.Ticketworkflowid);
            return workflowRepository.Where(w => flowIds.Contains(w.Id)).ToList()
                .SelectMany(flow => TicketFlow.StatusesOf(flow, transitions[flow.Id])).Distinct().ToList();
        }

        private async Task<bool> CanArchiveAsync(Project project) =>
            await projectAccess.CallerAsync() is { } user && projectAccess.MayUnarchive(await permissionResolver.LoadAsync(), user, project);

        private async Task<ProjectSettingsDto> BuildAsync(Project project, ProjectRights rights)
        {
            var projectId = project.Id;
            var statuses = (await statusRepository.GetAllAsync()).ToDictionary(s => s.Id);
            var types = (await typeRepository.GetAllAsync()).ToDictionary(t => t.Id);
            var used = projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(projectId)).ToList();
            var counts = ticketRepository.Where(t => t.Projectid == projectId && !t.Isdeleted)
                .GroupBy(t => new { t.Tickettypeid, t.Ticketstatusid })
                .Select(g => new { g.Key.Tickettypeid, g.Key.Ticketstatusid, Count = g.Count() })
                .ToList();

            // The workflows its types follow, and (2026-12-10) the project's own ones no type follows yet.
            var flowIds = used.Select(u => u.Ticketworkflowid)
                .Concat(workflowRepository.Where(w => w.Projectid == projectId && !w.Isdeleted).Select(w => w.Id).ToList()).Distinct().ToList();
            var flows = workflowRepository.Where(w => flowIds.Contains(w.Id)).OrderBy(w => w.Name).ToList();
            var transitions = transitionRepository.Where(t => flowIds.Contains(t.Ticketworkflowid)).ToList().ToLookup(t => t.Ticketworkflowid);
            var who = await moveRights.WhoAsync(transitions.SelectMany(g => g).ToList());
            var places = placeRepository.Where(p => flowIds.Contains(p.Ticketworkflowid)).ToList().ToLookup(p => p.Ticketworkflowid);
            int Place(Guid statusId) => statuses.TryGetValue(statusId, out var s) ? s.Category switch
            {
                App.Domain.Enums.TicketStatusCategory.ToDo => 0,
                App.Domain.Enums.TicketStatusCategory.InProgress => 1,
                _ => 2
            } : 3;
            // The board places the statuses of the workflows its types follow (one no type follows holds no ticket).
            var followed = used.Select(u => u.Ticketworkflowid).ToHashSet();
            var projectStatuses = flows.Where(f => followed.Contains(f.Id)).SelectMany(f => TicketFlow.StatusesOf(f, transitions[f.Id])).Distinct()
                .OrderBy(Place).ThenBy(s => statuses.GetValueOrDefault(s)?.Name).ToList();

            var columns = columnRepository.Where(c => c.Projectid == projectId).OrderBy(c => c.Sortorder).ThenBy(c => c.Name).ToList();
            var mapping = columnStatusRepository.Where(m => m.Projectid == projectId).ToList();

            var grants = await permissionResolver.LoadAsync();
            var assignees = await assigneeResolver.LoadAsync(DateTime.UtcNow);
            string Summary(Permission? rule) =>
                rule is null || rule.Assignees.Count == 0 ? Text.Of("projects.nobodyNamed")
                : string.Join(", ", rule.Assignees.OrderBy(a => a.Isexcluded).Select(assignees.LabelOf));

            var users = await userRepository.GetAllAsync();
            var typeFields = typeFieldRepository.Where(f => f.Ticketsetupid == setups.SetupIdOf(projectId)).OrderBy(f => f.Sortorder).ToList();
            var fields = fieldRepository.Where(f => !f.Isdeleted).OrderBy(f => f.Name).ToList();
            return new ProjectSettingsDto
            {
                Description = project.Description,
                CategoryId = project.Projectcategoryid,
                Categories = categoryRepository.Where(c => !c.Isdeleted).OrderBy(c => c.Name).ToList()
                    .Select(c => new TicketOptionDto { Id = c.Id, Name = c.Name }).ToList(),
                Tones = ProjectTones.All.ToList(),
                AllFeatures = ProjectFeatureRules.All.Select(f => f.ToString()).ToList(),
                CanArchive = await CanArchiveAsync(project),
                SetupName = project.Ticketsetupid is Guid shared ? setupNames.Where(s => s.Id == shared).Select(s => s.Name).FirstOrDefault() : null,
                Project = projectAccess.HeaderOf(project, rights),
                LeadUserId = project.Leaduserid,
                FormerCodes = formerCodeRepository.Where(f => f.Projectid == projectId).OrderBy(f => f.Createdat).Select(f => f.Code).ToList(),
                People = users.Where(u => !u.Isdeleted || u.Id == project.Leaduserid).OrderBy(u => u.Firstname).ThenBy(u => u.Lastname)
                    .Select(u => new PersonOptionDto { Id = u.Id, Name = PersonName.Of(u) }).ToList(),
                Types = types.Values.Where(t => !t.Isdeleted || used.Any(u => u.Tickettypeid == t.Id))
                    .OrderBy(t => t.Sortorder).ThenBy(t => t.Name)
                    .Select(t => new SettingsTypeDto
                    {
                        Id = t.Id,
                        Name = t.Name,
                        Kind = t.Kind.ToString(),
                        Enabled = used.Any(u => u.Tickettypeid == t.Id),
                        WorkflowId = used.FirstOrDefault(u => u.Tickettypeid == t.Id)?.Ticketworkflowid,
                        Tickets = counts.Where(c => c.Tickettypeid == t.Id).Sum(c => c.Count),
                        Fields = typeFields.Where(f => f.Tickettypeid == t.Id && fields.Any(x => x.Id == f.Ticketfieldid))
                            .Select(f => new SettingsTypeFieldDto { FieldId = f.Ticketfieldid, Required = f.Isrequired }).ToList()
                    }).ToList(),
                Fields = fields.Select(f => new SettingsFieldDto { Id = f.Id, Name = f.Name, Type = f.Datatype.ToString() }).ToList(),
                WhoChoices = who.Choices,
                Workflows = flows.Select(f =>
                {
                    var typesOf = used.Where(u => u.Ticketworkflowid == f.Id).Select(u => u.Tickettypeid).ToList();
                    return new SettingsWorkflowDto
                    {
                        Id = f.Id,
                        Name = f.Name,
                        InitialStatusId = f.Initialstatusid,
                        Moves = transitions[f.Id].OrderBy(t => t.Fromstatusid is not null).ThenBy(t => Place(t.Tostatusid))
                            .Select(t => SettingsMoveDto.Of(t, who)).ToList(),
                        Places = places[f.Id].Select(SettingsPlaceDto.Of).ToList(),
                        Types = typesOf.Select(id => types.GetValueOrDefault(id)?.Name ?? string.Empty).OrderBy(n => n).ToList(),
                        Tickets = counts.Where(c => typesOf.Contains(c.Tickettypeid)).GroupBy(c => c.Ticketstatusid)
                            .ToDictionary(g => g.Key, g => g.Sum(c => c.Count))
                    };
                }).ToList(),
                Statuses = statuses.Values.OrderBy(s => Place(s.Id)).ThenBy(s => s.Name).Select(SettingsStatusDto.Of).ToList(),
                CanAddStatus = await projectAccess.CallerAsync() is { } caller && grants.Has(caller, PermissionCodes.Admin),
                Columns = columns.Select(c => new SettingsColumnDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    WipLimit = c.Wiplimit,
                    StatusIds = mapping.Where(m => m.Projectboardcolumnid == c.Id).Select(m => m.Ticketstatusid).OrderBy(Place).ToList()
                }).ToList(),
                BoardStatusIds = projectStatuses,
                HiddenStatusIds = projectStatuses.Where(s => mapping.All(m => m.Ticketstatusid != s)).ToList(),
                Access = PermissionCatalog.All.Where(p => p.Scope == PermissionScope.Project).Select(p =>
                {
                    var own = grants.OwnProjectRule(p.Code, projectId);
                    return new SettingsAccessDto
                    {
                        Code = p.Code,
                        Label = p.Label,
                        OwnRule = own is not null,
                        Summary = Summary(own ?? grants.Find(p.Code))
                    };
                }).ToList()
            };
        }

        private static ServiceResult<ProjectSettingsDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<ProjectSettingsDto>.Fail(message, status);
    }
}
