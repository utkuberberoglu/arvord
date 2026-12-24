using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Net;
using PersonOptionDto = App.Application.Features.Designer.PersonOptionDto;

namespace App.Application.Features.Projects
{
    /// <summary>A project in the list: its lead and how many unfinished tickets it has (all, and the caller's).</summary>
    public record ProjectRowDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string LeadName { get; set; } = string.Empty;
        /// <summary>Tickets not finished (their status is not in the Done category).</summary>
        public int OpenCount { get; set; }
        /// <summary>The unfinished tickets the caller has.</summary>
        public int MineCount { get; set; }
        /// <summary>Its category (null: none), its colour (ProjectTones; null: the product's own), and whether it works in sprints (Scrum) or not (Kanban).</summary>
        public Guid? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        public string? Tone { get; set; }
        public bool IsScrum { get; set; }
        public bool IsArchived { get; set; }
        /// <summary>It uses its own setup; else it shares a company setup.</summary>
        public bool IsIndependent { get; set; }
    }

    /// <summary>The Projects screen: the projects the caller may see, and whether they may create one.</summary>
    public record ProjectsDto
    {
        public List<ProjectRowDto> Projects { get; set; } = new();
        public bool CanCreate { get; set; }
        /// <summary>The categories to filter by.</summary>
        public List<TicketOptionDto> Categories { get; set; } = new();
        /// <summary>The list shows the archived projects (else the others).</summary>
        public bool Archived { get; set; }
        /// <summary>Whether the caller may open the trash (the removed projects): who may create projects.</summary>
        public bool CanSeeTrash { get; set; }
    }

    /// <summary>A project in the trash: removed, to be brought back.</summary>
    public record TrashedProjectDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>When it was removed (the last change of its row: a removed project is changed no more).</summary>
        public DateTime? RemovedAt { get; set; }
    }

    /// <summary>A template a new project may start from: what it gives (its types, its workflow, its features).</summary>
    public record ProjectTemplateOptionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        /// <summary>Software or Business.</summary>
        public string Family { get; set; } = string.Empty;
        public bool IsScrum { get; set; }
        public List<string> Features { get; set; } = new();
        public List<string> Types { get; set; } = new();
        public string Workflow { get; set; } = string.Empty;
    }

    /// <summary>A ticket type to choose: its name and its kind (Epic, Standard, SubTask).</summary>
    public record TicketTypeOptionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
    }

    /// <summary>Something to choose by name (a workflow, a priority).</summary>
    public record TicketOptionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>What the "New project" window offers.</summary>
    public record NewProjectFormDto
    {
        /// <summary>The lead suggested: the caller.</summary>
        public Guid LeadUserId { get; set; }
        public List<PersonOptionDto> People { get; set; } = new();
        public List<TicketTypeOptionDto> Types { get; set; } = new();
        public List<TicketOptionDto> Workflows { get; set; } = new();
        /// <summary>Who may be put on "Who works on it": people, positions, departments.</summary>
        public List<FlowAssigneeDto> Targets { get; set; } = new();
        /// <summary>The templates to start from (Scrum, Kanban, Bug tracking...), the software ones first.</summary>
        public List<ProjectTemplateOptionDto> Templates { get; set; } = new();
        public List<TicketOptionDto> Categories { get; set; } = new();
        public List<string> Tones { get; set; } = new();
        /// <summary>The company setups a shared-setup project may use (2026-11-06).</summary>
        public List<TicketOptionDto> Setups { get; set; } = new();
    }

    /// <summary>
    /// A new project. With TemplateId it starts from the template (its types, a copy of its workflow, its features); without
    /// one, from the types and the workflow chosen, with every feature (as projects were made before templates). Workers
    /// becomes its own "work" rule (none: the general rule).
    /// </summary>
    /// SetupId (2026-11-06): the company setup a shared-setup project uses (its types, workflows and fields - the template
    /// then gives only its features); none: an independent project, with a setup of its own.
    public record CreateProjectRequest(string? Name, string? Code, Guid? LeadUserId, List<Guid>? TypeIds, Guid? WorkflowId, List<AssigneeRequest>? Workers,
        Guid? TemplateId = null, Guid? CategoryId = null, string? Tone = null, string? Description = null, Guid? SetupId = null);

    public record ProjectCreatedDto
    {
        public string Code { get; set; } = string.Empty;
    }

    /// <summary>
    /// The Projects screen (work tracking; user decision 2026-10-13): the projects a person may see, and creating one.
    /// A new project gets the ticket types chosen (all with the workflow chosen), a board with a column for each of
    /// that workflow's statuses, and - when people are named - its own "work" rule. Who may do what: ProjectAccess.
    /// </summary>
    public interface IProjectsService
    {
        Task<ServiceResult<ProjectsDto>> GetAsync(bool archived = false);
        Task<ServiceResult<NewProjectFormDto>> GetNewFormAsync();
        Task<ServiceResult<ProjectCreatedDto>> CreateAsync(CreateProjectRequest request);
        Task<ServiceResult<List<TrashedProjectDto>>> GetTrashAsync();
        Task<ServiceResult<List<TrashedProjectDto>>> RestoreAsync(Guid projectId);
    }

    public sealed class ProjectsService(
        IProjectAccess projectAccess,
        IPermissionResolver permissionResolver,
        IAssigneeResolver assigneeResolver,
        IAssignmentLists assignmentLists,
        IUserRepository userRepository,
        IPositionRepository positionRepository,
        IDepartmentRepository departmentRepository,
        IPermissionRepository permissionRepository,
        IGenericRepository<Project> projectRepository,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<TicketType> typeRepository,
        IGenericRepository<TicketStatus> statusRepository,
        IGenericRepository<TicketWorkflow> workflowRepository,
        IGenericRepository<TicketWorkflowTransition> transitionRepository,
        ITicketWorkflowBook workflowBook,
        IGenericRepository<TicketSetup> setupRepository,
        IGenericRepository<TicketSetupType> setupTypeRepository,
        IGenericRepository<ProjectTemplate> templateRepository,
        IGenericRepository<ProjectTemplateType> templateTypeRepository,
        IGenericRepository<ProjectTemplateFeature> templateFeatureRepository,
        IGenericRepository<ProjectFeature> featureRepository,
        IGenericRepository<ProjectCategory> categoryRepository,
        App.Application.Features.Processes.IProcessDataStore dataStore,
        IAppLocks locks,
        IUnitOfWork unitOfWork) : IProjectsService
    {
        private static string ChooseWho => Text.Of("common.signIn");

        /// <summary>A code that is taken (a project's now or before) - the one wording for it.</summary>
        public static string CodeTaken(string code) =>
            Text.Of("projects.codeTaken", new { code });

        public async Task<ServiceResult<ProjectsDto>> GetAsync(bool archived = false)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return ServiceResult<ProjectsDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            var grants = await permissionResolver.LoadAsync();
            var projects = (await projectRepository.GetAllAsync())
                .Where(p => !p.Isdeleted && p.Isarchived == archived && projectAccess.RightsOf(grants, user, p).CanBrowse)
                .OrderBy(p => p.Name)
                .ToList();
            var categories = categoryRepository.Where(c => !c.Isdeleted).OrderBy(c => c.Name).ToList();
            var scrum = featureRepository.Where(f => f.Feature == ProjectFeatureKind.Sprints).Select(f => f.Projectid).ToHashSet();
            var ids = projects.Select(p => p.Id).ToList();
            var userId = user.Id;
            var counts = ticketRepository
                .Where(t => ids.Contains(t.Projectid) && !t.Isdeleted && t.TicketStatus!.Category != TicketStatusCategory.Done)
                .GroupBy(t => t.Projectid)
                .Select(g => new { ProjectId = g.Key, Open = g.Count(), Mine = g.Count(t => t.Owneruserid == userId) })
                .ToList()
                .ToDictionary(c => c.ProjectId);
            var people = (await userRepository.GetAllAsync()).ToDictionary(u => u.Id);
            return ServiceResult<ProjectsDto>.Success(new ProjectsDto
            {
                CanCreate = projectAccess.CanCreate(grants, user),
                CanSeeTrash = projectAccess.CanCreate(grants, user),
                Archived = archived,
                Categories = categories.Select(c => new TicketOptionDto { Id = c.Id, Name = c.Name }).ToList(),
                Projects = projects.Select(p => new ProjectRowDto
                {
                    Id = p.Id,
                    Code = p.Code,
                    Name = p.Name,
                    LeadName = people.TryGetValue(p.Leaduserid, out var lead) ? PersonName.Of(lead) : string.Empty,
                    OpenCount = counts.TryGetValue(p.Id, out var count) ? count.Open : 0,
                    MineCount = counts.TryGetValue(p.Id, out var mine) ? mine.Mine : 0,
                    CategoryId = p.Projectcategoryid,
                    CategoryName = categories.FirstOrDefault(c => c.Id == p.Projectcategoryid)?.Name,
                    Tone = p.Tone,
                    IsScrum = scrum.Contains(p.Id),
                    IsArchived = p.Isarchived,
                    IsIndependent = ProjectKinds.IsIndependent(p)
                }).ToList()
            });
        }

        public async Task<ServiceResult<NewProjectFormDto>> GetNewFormAsync()
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return ServiceResult<NewProjectFormDto>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            if (!projectAccess.CanCreate(await permissionResolver.LoadAsync(), user))
                return ServiceResult<NewProjectFormDto>.Fail(OnlyCreators, HttpStatusCode.Forbidden);

            var people = await userRepository.GetAllAsync();
            var assignees = await assigneeResolver.LoadAsync(DateTime.UtcNow);
            return ServiceResult<NewProjectFormDto>.Success(new NewProjectFormDto
            {
                LeadUserId = user.Id,
                People = people.Where(u => !u.Isdeleted).OrderBy(u => u.Firstname).ThenBy(u => u.Lastname)
                    .Select(u => new PersonOptionDto { Id = u.Id, Name = PersonName.Of(u) }).ToList(),
                Types = (await typeRepository.GetAllAsync()).Where(t => !t.Isdeleted).OrderBy(t => t.Sortorder).ThenBy(t => t.Name)
                    .Select(t => new TicketTypeOptionDto { Id = t.Id, Name = t.Name, Kind = t.Kind.ToString() }).ToList(),
                Workflows = (await workflowRepository.GetAllAsync()).Where(w => !w.Isdeleted && w.Projectid == null).OrderBy(w => w.Name)
                    .Select(w => new TicketOptionDto { Id = w.Id, Name = w.Name }).ToList(),
                Targets = assignees.Choices(people, await positionRepository.GetAllAsync(), await departmentRepository.GetAllAsync(), AssigneeTypes.People),
                Templates = await TemplatesAsync(),
                Categories = categoryRepository.Where(c => !c.Isdeleted).OrderBy(c => c.Name).ToList()
                    .Select(c => new TicketOptionDto { Id = c.Id, Name = c.Name }).ToList(),
                Tones = ProjectTones.All.ToList(),
                Setups = setupRepository.Where(s => s.Projectid == null && !s.Isdeleted).OrderBy(s => s.Name).ToList()
                    .Select(s => new TicketOptionDto { Id = s.Id, Name = s.Name }).ToList()
            });
        }

        public async Task<ServiceResult<ProjectCreatedDto>> CreateAsync(CreateProjectRequest request)
        {
            static ServiceResult<ProjectCreatedDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
                ServiceResult<ProjectCreatedDto>.Fail(message, status);

            var user = await projectAccess.CallerAsync();
            if (user is null)
                return Fail(ChooseWho, HttpStatusCode.Forbidden);
            if (!projectAccess.CanCreate(await permissionResolver.LoadAsync(), user))
                return Fail(OnlyCreators, HttpStatusCode.Forbidden);

            var name = request.Name?.Trim() ?? string.Empty;
            if (name.Length == 0)
                return Fail(Text.Of("projects.nameProject"));
            if (name.Length > 200)
                return Fail(Text.Of("projects.nameTooLong"));
            var code = TicketKeys.NormalizeCode(request.Code);
            if (TicketKeys.CodeProblem(code) is { } codeProblem)
                return Fail(codeProblem);
            if (await projectAccess.IsCodeTakenAsync(code, null))
                return Fail(CodeTaken(code));
            if (await projectRepository.AnyAsync(p => p.Name == name && !p.Isdeleted))
                return Fail(Text.Of("projects.nameTaken", new { name }));
            var lead = request.LeadUserId is Guid leadId ? await userRepository.GetByIdAsync(leadId) : null;
            if (lead is null || lead.Isdeleted)
                return Fail(Text.Of("projects.chooseLead"));

            var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            if (description?.Length > 2000)
                return Fail(Text.Of("projects.descriptionTooLong"));
            if (request.CategoryId is Guid categoryId && await categoryRepository.GetByIdAsync(categoryId) is not { Isdeleted: false })
                return Fail(Text.Of("projects.categoryNotFound"));
            if (!ProjectTones.TryRead(request.Tone, out var tone))
                return Fail(Text.Of("projects.chooseColour"));

            // From a project template: its types, its workflow, its features; else what was chosen, with every feature.
            var typeIds = (request.TypeIds ?? []).Distinct().ToList();
            var workflowId = request.WorkflowId;
            IReadOnlyCollection<ProjectFeatureKind> features = ProjectFeatureRules.Everything;
            if (request.TemplateId is Guid templateId)
            {
                if (await templateRepository.GetByIdAsync(templateId) is not { Isdeleted: false } projectTemplate)
                    return Fail(Text.Of("projects.templateNotFound"));
                typeIds = templateTypeRepository.Where(t => t.Projecttemplateid == templateId).Select(t => t.Tickettypeid).ToList();
                workflowId = projectTemplate.Ticketworkflowid;
                features = templateFeatureRepository.Where(f => f.Projecttemplateid == templateId).Select(f => f.Feature).ToList();
            }
            // A shared-setup project uses the company setup's types and workflows as they are; an independent one gets its own
            // setup: the types chosen, each following its own copy of the workflow chosen (user decision 2026-10-30).
            TicketSetup? shared = null;
            List<TicketType> types = [];
            TicketWorkflow? template = null;
            List<Guid> statusIds;
            Guid initialStatus;
            if (request.SetupId is Guid setupId)
            {
                shared = await setupRepository.GetByIdAsync(setupId);
                if (shared is null || shared.Isdeleted || shared.Projectid is not null)
                    return Fail(Text.Of("projects.setupNotFound"));
                var flows = setupTypeRepository.Where(t => t.Ticketsetupid == setupId).Select(t => t.Ticketworkflowid).Distinct().ToList();
                if (flows.Count == 0)
                    return Fail(Text.Of("projects.setupHasNoType"));
                var workflows = workflowRepository.Where(w => flows.Contains(w.Id)).ToList();
                statusIds = workflows.SelectMany(w => TicketFlow.StatusesOf(w, transitionRepository.Where(t => t.Ticketworkflowid == w.Id).ToList())).Distinct().ToList();
                initialStatus = workflows.OrderBy(w => w.Name).First().Initialstatusid;
            }
            else
            {
                if (typeIds.Count == 0)
                    return Fail(Text.Of("projects.chooseType"));
                types = typeRepository.Where(t => typeIds.Contains(t.Id) && !t.Isdeleted && t.Projectid == null).ToList();
                if (types.Count == 0 || (request.TemplateId is null && types.Count != typeIds.Count))
                    return Fail(Text.Of("projects.chosenTypeNotFound"));
                template = workflowId is Guid flow ? await workflowRepository.GetByIdAsync(flow) : null;
                if (template is null || template.Isdeleted || template.Projectid is not null)
                    return Fail(Text.Of("projects.chooseWorkflow"));
                var flowId = template.Id;
                statusIds = TicketFlow.StatusesOf(template, transitionRepository.Where(t => t.Ticketworkflowid == flowId).ToList()).ToList();
                initialStatus = template.Initialstatusid;
            }
            var statuses = statusRepository.Where(s => statusIds.Contains(s.Id)).ToList();

            var (workers, listProblem) = await assignmentLists.ReplaceAsync(null, request.Workers, AssigneeTypes.People,
                Text.Of("projects.workerTargets"));
            if (listProblem is not null)
                return Fail(listProblem);

            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(TicketBook.CodesLock); // checked free and taken as one step
            if (await projectAccess.IsCodeTakenAsync(code, null))
                return Fail(CodeTaken(code));
            var now = DateTime.UtcNow;
            var project = new Project
            {
                Id = Guid.NewGuid(), Code = code, Name = name, Leaduserid = lead.Id, Createdat = now,
                Description = description, Projectcategoryid = request.CategoryId, Tone = tone, Ticketsetupid = shared?.Id
            };
            await projectRepository.AddAsync(project);
            foreach (var feature in features)
                project.Features.Add(new ProjectFeature { Projectid = project.Id, Feature = feature, Createdat = now });
            if (shared is null)
            {
                var workflow = await workflowBook.CopyAsync(template!, project.Id);
                var own = new TicketSetup { Id = Guid.NewGuid(), Name = name, Projectid = project.Id, Createdat = now };
                foreach (var type in types)
                    own.Types.Add(new TicketSetupType { Ticketsetupid = own.Id, Tickettypeid = type.Id, Ticketworkflowid = workflow.Id, Createdat = now });
                await setupRepository.AddAsync(own);
            }
            foreach (var column in BoardLayout.ColumnsFor(project.Id, statuses, initialStatus, now))
                project.BoardColumns.Add(column);
            // The people named work in it by the project's own rule; nobody named: it follows the general rule.
            if (workers is not null)
                await permissionRepository.AddAsync(new Permission
                {
                    Id = Guid.NewGuid(),
                    Code = PermissionCodes.ProjectWork,
                    Projectid = project.Id,
                    Assignment = workers,
                    Createdat = now
                });
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return ServiceResult<ProjectCreatedDto>.Success(new ProjectCreatedDto { Code = code });
        }

        // The templates offered, the software ones first; with what each gives, in words.
        private async Task<List<ProjectTemplateOptionDto>> TemplatesAsync()
        {
            var types = (await typeRepository.GetAllAsync()).ToDictionary(t => t.Id);
            var workflows = workflowRepository.Where(w => w.Projectid == null).ToList().ToDictionary(w => w.Id);
            var typesOf = templateTypeRepository.Where(t => true).ToList().ToLookup(t => t.Projecttemplateid);
            var featuresOf = templateFeatureRepository.Where(f => true).ToList().ToLookup(f => f.Projecttemplateid);
            return templateRepository.Where(t => !t.Isdeleted).ToList()
                .OrderBy(t => t.Family).ThenBy(t => t.Sortorder).ThenBy(t => t.Name)
                .Select(t =>
                {
                    var features = featuresOf[t.Id].Select(f => f.Feature).ToList();
                    return new ProjectTemplateOptionDto
                    {
                        Id = t.Id,
                        Name = t.Name,
                        Description = t.Description,
                        Family = t.Family.ToString(),
                        IsScrum = ProjectFeatureRules.IsScrum(features),
                        Features = ProjectFeatureRules.All.Where(features.Contains).Select(f => f.ToString()).ToList(),
                        Types = typesOf[t.Id].Select(x => types.GetValueOrDefault(x.Tickettypeid)).Where(x => x is { Isdeleted: false })
                            .OrderBy(x => x!.Sortorder).Select(x => x!.Name).ToList(),
                        Workflow = workflows.GetValueOrDefault(t.Ticketworkflowid)?.Name ?? string.Empty
                    };
                }).ToList();
        }

        // ---- The trash: removed projects, brought back by who may create projects ----------------

        public async Task<ServiceResult<List<TrashedProjectDto>>> GetTrashAsync()
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return ServiceResult<List<TrashedProjectDto>>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            if (!projectAccess.CanCreate(await permissionResolver.LoadAsync(), user))
                return ServiceResult<List<TrashedProjectDto>>.Fail(OnlyCreators, HttpStatusCode.Forbidden);
            return ServiceResult<List<TrashedProjectDto>>.Success(Trash());
        }

        public async Task<ServiceResult<List<TrashedProjectDto>>> RestoreAsync(Guid projectId)
        {
            var user = await projectAccess.CallerAsync();
            if (user is null)
                return ServiceResult<List<TrashedProjectDto>>.Fail(ChooseWho, HttpStatusCode.Forbidden);
            if (!projectAccess.CanCreate(await permissionResolver.LoadAsync(), user))
                return ServiceResult<List<TrashedProjectDto>>.Fail(OnlyCreators, HttpStatusCode.Forbidden);
            var project = await projectRepository.GetByIdAsync(projectId);
            if (project is null || !project.Isdeleted)
                return ServiceResult<List<TrashedProjectDto>>.Fail(Text.Of("projects.notInTrash"), HttpStatusCode.NotFound);
            var name = project.Name;
            if (await projectRepository.AnyAsync(p => p.Id != projectId && p.Name == name && !p.Isdeleted))
                return ServiceResult<List<TrashedProjectDto>>.Fail(Text.Of("projects.nameTakenNow", new { name }));
            project.Isdeleted = false;
            projectRepository.Update(project);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<List<TrashedProjectDto>>.Success(Trash());
        }

        private List<TrashedProjectDto> Trash() =>
            projectRepository.Where(p => p.Isdeleted).ToList()
                .OrderByDescending(p => p.Updatedat ?? p.Createdat)
                .Select(p => new TrashedProjectDto { Id = p.Id, Code = p.Code, Name = p.Name, RemovedAt = p.Updatedat })
                .ToList();

        private static string OnlyCreators => Text.Of("projects.onlyCreators");
    }
}
