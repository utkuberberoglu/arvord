using App.Application.Contracts.Persistence;
using App.Application.Features.Assignments;
using App.Application.Features.Caching;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Net;

namespace App.Application.Features.Projects
{
    /// <summary>A ticket type of the company's list; InUse: how many projects use it (it keeps its kind then).</summary>
    public record DefinitionTypeDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>Epic, Standard or SubTask.</summary>
        public string Kind { get; set; } = string.Empty;
        public int InUse { get; set; }
    }

    /// <summary>A priority, a status, a link type or a custom field of the company's list, with how much uses it.</summary>
    public record DefinitionItemDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>A status's category (ToDo, InProgress, Done), a field's type (Text…), a link type's inward name; empty otherwise.</summary>
        public string Detail { get; set; } = string.Empty;
        /// <summary>Tickets with the priority; workflows with the status; links of the type; values of the field.</summary>
        public int InUse { get; set; }
        /// <summary>An Option field's choices.</summary>
        public List<TicketOptionDto> Options { get; set; } = new();
        /// <summary>A status no ticket moves into any more (2026-12-10).</summary>
        public bool IsPassive { get; set; }
        /// <summary>Who hears a ticket moved into the status, besides the ticket's people (2026-12-10).</summary>
        public List<FlowAssigneeDto> Notify { get; set; } = new();
    }

    /// <summary>Administration → Work tracking: the definitions every project shares, and the workflow templates new projects start from.</summary>
    public record TicketSettingsDto
    {
        public List<DefinitionTypeDto> Types { get; set; } = new();
        public List<DefinitionItemDto> Priorities { get; set; } = new();
        /// <summary>How a done ticket may end (2026-11-06): the first is given when nobody chooses.</summary>
        public List<DefinitionItemDto> Resolutions { get; set; } = new();
        public List<DefinitionItemDto> Statuses { get; set; } = new();
        public List<SettingsWorkflowDto> Workflows { get; set; } = new();
        /// <summary>What a move's "who" may take: people, positions, departments.</summary>
        public List<FlowAssigneeDto> WhoChoices { get; set; } = new();
        /// <summary>Every status, deleted ones too (the workflow editor names what it holds).</summary>
        public List<SettingsStatusDto> AllStatuses { get; set; } = new();
        public List<DefinitionItemDto> LinkTypes { get; set; } = new();
        public List<DefinitionItemDto> Fields { get; set; } = new();
        /// <summary>What a new project starts from (2026-11-06): Scrum, Kanban, Bug tracking... in their order.</summary>
        public List<ProjectTemplateSettingDto> ProjectTemplates { get; set; } = new();
        /// <summary>The project categories (Detail: the description; InUse: projects in it).</summary>
        public List<DefinitionItemDto> Categories { get; set; } = new();
        /// <summary>Every feature a template can turn on, in order.</summary>
        public List<string> AllFeatures { get; set; } = new();
        /// <summary>The company's setups (2026-11-06): what shared-setup projects use.</summary>
        public List<SetupSettingDto> Setups { get; set; } = new();
    }

    /// <summary>A company setup: its types (each with its workflow), each type's fields, and how many projects share it.</summary>
    public record SetupSettingDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public List<SetupTypeDto> Types { get; set; } = new();
        public List<SetupFieldDto> Fields { get; set; } = new();
        public int Projects { get; set; }
    }

    public record SetupTypeDto
    {
        public Guid TypeId { get; set; }
        public Guid WorkflowId { get; set; }
    }

    public record SetupFieldDto
    {
        public Guid TypeId { get; set; }
        public Guid FieldId { get; set; }
        public bool Required { get; set; }
    }

    public record SetupTypeRequest(Guid TypeId, Guid WorkflowId);
    public record SetupFieldRequest(Guid TypeId, Guid FieldId, bool Required);
    /// <summary>One company setup as the page sends it (Id null: new): its types with their workflows, the types' fields in order.</summary>
    public record SetupRequest(Guid? Id, string? Name, string? Description, List<SetupTypeRequest>? Types, List<SetupFieldRequest>? Fields);
    /// <summary>Every company setup; one left out is removed - only when no project shares it.</summary>
    public record SaveSetupsRequest(List<SetupRequest>? Setups);

    /// <summary>A project template as Administration edits it: its types, its company workflow, its features.</summary>
    public record ProjectTemplateSettingDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        /// <summary>Software or Business.</summary>
        public string Family { get; set; } = string.Empty;
        public Guid WorkflowId { get; set; }
        public List<Guid> TypeIds { get; set; } = new();
        public List<string> Features { get; set; } = new();
    }

    /// <summary>One project template as the page sends it (Id null: new).</summary>
    public record ProjectTemplateRequest(Guid? Id, string? Name, string? Description, string? Family, Guid? WorkflowId, List<Guid>? TypeIds, List<string>? Features);
    /// <summary>Every project template, in its order; one left out is removed (soft): projects made from it are their own.</summary>
    public record SaveProjectTemplatesRequest(List<ProjectTemplateRequest>? Templates);

    /// <summary>
    /// One row of a definition list as the page sends it: an existing one by Id (null: new), its name and its detail (see
    /// DefinitionItemDto). A status's also: Passive, and Notify (who hears a ticket moved into it); null: kept as it is.
    /// </summary>
    public record DefinitionItemRequest(Guid? Id, string? Name, string? Detail, List<DefinitionItemRequest>? Options = null,
        bool? Passive = null, List<AssigneeRequest>? Notify = null);
    /// <summary>A status made from a workflow editor (2026-12-10): its name and category (ToDo, InProgress, Done).</summary>
    public record NewStatusRequest(string? Name, string? Category);
    /// <summary>A whole list in its order; a row left out is removed (soft), when nothing still uses it.</summary>
    public record SaveDefinitionsRequest(List<DefinitionItemRequest>? Items);
    public record NewTemplateRequest(string? Name);

    /// <summary>
    /// Administration → Work tracking (user decision 2026-10-30): the company's ticket types, priorities, statuses, link
    /// types and custom fields, and the workflow templates a new project copies (its own workflow is changed in its
    /// Settings). Every list is saved whole, in its order: a new row is added, a changed one changed, a missing one
    /// removed (soft - what already holds it keeps showing it). The rules: names unique in their list; a type used by a
    /// project keeps its kind and stays until no project uses it; a status in a workflow keeps its category and stays
    /// until no workflow has it; a field with values keeps its type; one template at least. Workflows: TicketWorkflowBook.
    /// </summary>
    public interface ITicketSettingsService
    {
        Task<ServiceResult<TicketSettingsDto>> GetAsync();
        Task<ServiceResult<TicketSettingsDto>> SaveTypesAsync(SaveDefinitionsRequest request);
        Task<ServiceResult<TicketSettingsDto>> SavePrioritiesAsync(SaveDefinitionsRequest request);
        Task<ServiceResult<TicketSettingsDto>> SaveResolutionsAsync(SaveDefinitionsRequest request);
        Task<ServiceResult<TicketSettingsDto>> SaveStatusesAsync(SaveDefinitionsRequest request);

        /// <summary>One new company status, made from a workflow editor (Administration's or a project's): the editor puts it in its workflow.</summary>
        Task<ServiceResult<SettingsStatusDto>> AddStatusAsync(NewStatusRequest request);
        Task<ServiceResult<TicketSettingsDto>> SaveLinkTypesAsync(SaveDefinitionsRequest request);
        Task<ServiceResult<TicketSettingsDto>> SaveFieldsAsync(SaveDefinitionsRequest request);
        Task<ServiceResult<TicketSettingsDto>> AddTemplateAsync(NewTemplateRequest request);
        Task<ServiceResult<TicketSettingsDto>> SaveTemplateAsync(Guid id, SaveWorkflowRequest request);
        Task<ServiceResult<TicketSettingsDto>> DeleteTemplateAsync(Guid id);
        Task<ServiceResult<TicketSettingsDto>> SaveProjectTemplatesAsync(SaveProjectTemplatesRequest request);
        Task<ServiceResult<TicketSettingsDto>> SaveCategoriesAsync(SaveDefinitionsRequest request);
        Task<ServiceResult<TicketSettingsDto>> SaveSetupsAsync(SaveSetupsRequest request);
    }

    public sealed class TicketSettingsService(
        ITicketWorkflowBook workflowBook,
        IGenericRepository<TicketType> typeRepository,
        IGenericRepository<TicketPriority> priorityRepository,
        IGenericRepository<TicketStatus> statusRepository,
        IGenericRepository<TicketWorkflow> workflowRepository,
        IGenericRepository<TicketWorkflowTransition> transitionRepository,
        IGenericRepository<TicketLinkType> linkTypeRepository,
        IGenericRepository<TicketField> fieldRepository,
        IGenericRepository<TicketFieldOption> optionRepository,
        IGenericRepository<TicketSetupType> projectTypeRepository,
        IProjectSetup setups,
        IGenericRepository<TicketSetup> setupRepository,
        IGenericRepository<TicketSetupField> setupFieldRepository,
        IGenericRepository<ProjectTicket> ticketRepository,
        IGenericRepository<ProjectTicketLink> linkRepository,
        IGenericRepository<ProjectTicketFieldValue> valueRepository,
        IGenericRepository<ProjectTemplate> projectTemplateRepository,
        IGenericRepository<ProjectTemplateType> projectTemplateTypeRepository,
        IGenericRepository<ProjectTemplateFeature> projectTemplateFeatureRepository,
        IGenericRepository<ProjectCategory> categoryRepository,
        IGenericRepository<Project> projectRepository,
        IGenericRepository<TicketResolution> resolutionRepository,
        IUnitOfWork unitOfWork,
        ITicketMoveRights moveRights,
        IGenericRepository<TicketWorkflowPlace> placeRepository,
        IAssignmentRepository assignmentRepository,
        IAssignmentLists assignmentLists,
        IGenericRepository<Assignee> assigneeRepository,
        IOrganizationRows organization) : ITicketSettingsService
    {
        public async Task<ServiceResult<TicketSettingsDto>> GetAsync() => ServiceResult<TicketSettingsDto>.Success(await BuildAsync());

        public async Task<ServiceResult<TicketSettingsDto>> SaveTypesAsync(SaveDefinitionsRequest request)
        {
            var rows = (await typeRepository.GetAllAsync()).Where(t => !t.Isdeleted && t.Projectid == null).ToList();
            var used = projectTypeRepository.Where(_ => true).GroupBy(t => t.Tickettypeid).Select(g => new { g.Key, Count = g.Count() }).ToList().ToDictionary(x => x.Key, x => x.Count);
            var (items, problem) = Check(request, 100, Text.Of("workTracking.whatTicketType"));
            if (problem is not null)
                return Fail(problem);
            if (items.Count == 0)
                return Fail(Text.Of("workTracking.keepOneType"));
            foreach (var gone in rows.Where(r => items.All(i => i.Id != r.Id)))
            {
                if (used.TryGetValue(gone.Id, out var setupsUsing))
                    return Fail(setupsUsing == 1
                        ? Text.Of("workTracking.typeInSetupsOne", new { name = gone.Name, count = setupsUsing })
                        : Text.Of("workTracking.typeInSetupsMany", new { name = gone.Name, count = setupsUsing }));
                gone.Isdeleted = true;
            }
            for (var i = 0; i < items.Count; i++)
            {
                if (!Enum.TryParse<TicketTypeKind>(items[i].Detail, out var kind))
                    return Fail(Text.Of("workTracking.typeKind"));
                var row = items[i].Id is Guid id ? rows.FirstOrDefault(r => r.Id == id) : null;
                if (items[i].Id is not null && row is null)
                    return Fail(Text.Of("workTracking.typeGone"), HttpStatusCode.Conflict);
                if (row is null)
                {
                    await typeRepository.AddAsync(new TicketType { Id = Guid.NewGuid(), Name = items[i].Name, Kind = kind, Sortorder = i + 1 });
                    continue;
                }
                if (row.Kind != kind && used.ContainsKey(row.Id))
                    return Fail(Text.Of("workTracking.typeKeepsKind", new { name = row.Name }));
                (row.Name, row.Kind, row.Sortorder) = (items[i].Name, kind, i + 1);
            }
            return await SaveAsync();
        }

        public async Task<ServiceResult<TicketSettingsDto>> SavePrioritiesAsync(SaveDefinitionsRequest request)
        {
            var rows = (await priorityRepository.GetAllAsync()).Where(t => !t.Isdeleted).ToList();
            var (items, problem) = Check(request, 100, Text.Of("workTracking.whatPriority"));
            if (problem is not null)
                return Fail(problem);
            // A priority taken away stays on the tickets that have it; it is no longer offered.
            foreach (var gone in rows.Where(r => items.All(i => i.Id != r.Id)))
                gone.Isdeleted = true;
            for (var i = 0; i < items.Count; i++)
            {
                var row = items[i].Id is Guid id ? rows.FirstOrDefault(r => r.Id == id) : null;
                if (items[i].Id is not null && row is null)
                    return Fail(Text.Of("workTracking.priorityGone"), HttpStatusCode.Conflict);
                if (row is null)
                    await priorityRepository.AddAsync(new TicketPriority { Id = Guid.NewGuid(), Name = items[i].Name, Sortorder = i + 1 });
                else
                    (row.Name, row.Sortorder) = (items[i].Name, i + 1);
            }
            return await SaveAsync();
        }

        // Like the priorities: one taken away stays on the tickets that have it and is no longer given; one is always kept.
        public async Task<ServiceResult<TicketSettingsDto>> SaveResolutionsAsync(SaveDefinitionsRequest request)
        {
            var rows = (await resolutionRepository.GetAllAsync()).Where(r => !r.Isdeleted).ToList();
            var (items, problem) = Check(request, 100, Text.Of("workTracking.whatResolution"));
            if (problem is not null)
                return Fail(problem);
            if (items.Count == 0)
                return Fail(Text.Of("workTracking.keepOneResolution"));
            foreach (var gone in rows.Where(r => items.All(i => i.Id != r.Id)))
                gone.Isdeleted = true;
            for (var i = 0; i < items.Count; i++)
            {
                var row = items[i].Id is Guid id ? rows.FirstOrDefault(r => r.Id == id) : null;
                if (items[i].Id is not null && row is null)
                    return Fail(Text.Of("workTracking.resolutionGone"), HttpStatusCode.Conflict);
                if (row is null)
                    await resolutionRepository.AddAsync(new TicketResolution { Id = Guid.NewGuid(), Name = items[i].Name, Sortorder = i + 1 });
                else
                    (row.Name, row.Sortorder) = (items[i].Name, i + 1);
            }
            return await SaveAsync();
        }

        // Each status: its name and category; passive (never a workflow's start: TicketWorkflowBook refuses one there too) and who
        // hears a ticket moved into it (its list, written by AssignmentLists) - both kept when not sent.
        public async Task<ServiceResult<TicketSettingsDto>> SaveStatusesAsync(SaveDefinitionsRequest request)
        {
            var rows = (await statusRepository.GetAllAsync()).Where(t => !t.Isdeleted && t.Projectid == null).ToList();
            var inFlows = WorkflowsPerStatus();
            var (items, problem) = Check(request, 100, Text.Of("workTracking.whatStatus"));
            if (problem is not null)
                return Fail(problem);
            var starts = workflowRepository.Where(w => !w.Isdeleted).Select(w => new { w.Initialstatusid, w.Name }).ToList();
            foreach (var gone in rows.Where(r => items.All(i => i.Id != r.Id)))
            {
                if (inFlows.TryGetValue(gone.Id, out var flows))
                    return Fail(flows == 1
                        ? Text.Of("workTracking.statusInWorkflowsOne", new { name = gone.Name, count = flows })
                        : Text.Of("workTracking.statusInWorkflowsMany", new { name = gone.Name, count = flows }));
                gone.Isdeleted = true;
            }
            foreach (var item in items)
            {
                if (!Enum.TryParse<TicketStatusCategory>(item.Detail, out var category))
                    return Fail(Text.Of("workTracking.statusCategory"));
                var row = item.Id is Guid id ? rows.FirstOrDefault(r => r.Id == id) : null;
                if (item.Id is not null && row is null)
                    return Fail(Text.Of("workTracking.statusGone"), HttpStatusCode.Conflict);
                if (row is null)
                {
                    row = new TicketStatus { Id = Guid.NewGuid(), Name = item.Name, Category = category };
                    await statusRepository.AddAsync(row);
                }
                else
                {
                    if (row.Category != category && inFlows.ContainsKey(row.Id))
                        return Fail(Text.Of("workTracking.statusKeepsCategory", new { name = row.Name }));
                    (row.Name, row.Category) = (item.Name, category);
                }
                if (item.Passive is bool passive)
                {
                    if (passive && starts.FirstOrDefault(w => w.Initialstatusid == row.Id) is { } start)
                        return Fail(Text.Of("workTracking.passiveStart", new { name = item.Name, workflow = start.Name }));
                    row.Ispassive = passive;
                }
                if (item.Notify is { } notify)
                {
                    var held = await assignmentRepository.GetListAsync(row.Notifyassignmentid);
                    var (list, listProblem) = await assignmentLists.ReplaceAsync(held, notify, AssigneeTypes.People, Text.Of("workTracking.notifyUnknown"));
                    if (listProblem is not null)
                        return Fail(listProblem);
                    if (list is not null && held is null)
                    {
                        list.Id = Guid.NewGuid();
                        await assignmentRepository.AddAsync(list);
                    }
                    row.Notifyassignmentid = list?.Id;
                }
            }
            return await SaveAsync();
        }

        public async Task<ServiceResult<SettingsStatusDto>> AddStatusAsync(NewStatusRequest request)
        {
            var name = request.Name?.Trim() ?? string.Empty;
            if (name.Length == 0)
                return ServiceResult<SettingsStatusDto>.Fail(Text.Of("workTracking.nameStatus"));
            if (name.Length > 100)
                return ServiceResult<SettingsStatusDto>.Fail(Text.Of("workTracking.nameTooLong", new { what = Text.Of("workTracking.whatStatus"), max = 100 }));
            if (!Enum.TryParse<TicketStatusCategory>(request.Category, out var category))
                return ServiceResult<SettingsStatusDto>.Fail(Text.Of("workTracking.statusCategory"));
            if (statusRepository.Where(s => !s.Isdeleted && s.Projectid == null && s.Name == name).Any())
                return ServiceResult<SettingsStatusDto>.Fail(Text.Of("workTracking.twoCalled", new { name }));
            var row = new TicketStatus { Id = Guid.NewGuid(), Name = name, Category = category };
            await statusRepository.AddAsync(row);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<SettingsStatusDto>.Success(SettingsStatusDto.Of(row));
        }

        public async Task<ServiceResult<TicketSettingsDto>> SaveLinkTypesAsync(SaveDefinitionsRequest request)
        {
            var rows = (await linkTypeRepository.GetAllAsync()).Where(t => !t.Isdeleted).ToList();
            var (items, problem) = Check(request, 100, Text.Of("workTracking.whatLinkType"));
            if (problem is not null)
                return Fail(problem);
            // A link type taken away stays on the links made with it; it is no longer offered.
            foreach (var gone in rows.Where(r => items.All(i => i.Id != r.Id)))
                gone.Isdeleted = true;
            foreach (var item in items)
            {
                var inward = item.Detail?.Trim() ?? string.Empty;
                if (inward.Length == 0 || inward.Length > 100)
                    return Fail(Text.Of("workTracking.linkInward", new { name = item.Name }));
                var row = item.Id is Guid id ? rows.FirstOrDefault(r => r.Id == id) : null;
                if (item.Id is not null && row is null)
                    return Fail(Text.Of("workTracking.linkTypeGone"), HttpStatusCode.Conflict);
                if (row is null)
                    await linkTypeRepository.AddAsync(new TicketLinkType { Id = Guid.NewGuid(), Outwardname = item.Name, Inwardname = inward });
                else
                    (row.Outwardname, row.Inwardname) = (item.Name, inward);
            }
            return await SaveAsync();
        }

        public async Task<ServiceResult<TicketSettingsDto>> SaveFieldsAsync(SaveDefinitionsRequest request)
        {
            var rows = (await fieldRepository.GetAllAsync()).Where(t => !t.Isdeleted && t.Projectid == null).ToList();
            var options = (await optionRepository.GetAllAsync()).Where(o => !o.Isdeleted).ToList();
            var withValues = valueRepository.Where(_ => true).Select(v => v.Ticketfieldid).Distinct().ToList().ToHashSet();
            var (items, problem) = Check(request, 200, Text.Of("workTracking.whatCustomField"));
            if (problem is not null)
                return Fail(problem);
            // A field taken away keeps its values (history); it is no longer shown or offered.
            foreach (var gone in rows.Where(r => items.All(i => i.Id != r.Id)))
                gone.Isdeleted = true;
            foreach (var item in items)
            {
                if (!Enum.TryParse<TicketFieldType>(item.Detail, out var type))
                    return Fail(Text.Of("workTracking.fieldType"));
                var row = item.Id is Guid id ? rows.FirstOrDefault(r => r.Id == id) : null;
                if (item.Id is not null && row is null)
                    return Fail(Text.Of("workTracking.fieldGone"), HttpStatusCode.Conflict);
                if (row is null)
                {
                    row = new TicketField { Id = Guid.NewGuid(), Name = item.Name, Datatype = type };
                    await fieldRepository.AddAsync(row);
                }
                else
                {
                    if (row.Datatype != type && withValues.Contains(row.Id))
                        return Fail(Text.Of("workTracking.fieldKeepsType", new { name = row.Name }));
                    (row.Name, row.Datatype) = (item.Name, type);
                }
                // An Option field's choices, in their order (others have none).
                var (choices, choiceProblem) = Check(new SaveDefinitionsRequest(type == TicketFieldType.Option ? item.Options : []), 200, Text.Of("workTracking.whatChoiceOf", new { name = item.Name }));
                if (choiceProblem is not null)
                    return Fail(choiceProblem);
                if (type == TicketFieldType.Option && choices.Count == 0)
                    return Fail(Text.Of("workTracking.giveChoices", new { name = item.Name }));
                var fieldId = row.Id;
                var current = options.Where(o => o.Ticketfieldid == fieldId).ToList();
                foreach (var gone in current.Where(o => choices.All(c => c.Id != o.Id)))
                    gone.Isdeleted = true;
                for (var i = 0; i < choices.Count; i++)
                {
                    var option = choices[i].Id is Guid optionId ? current.FirstOrDefault(o => o.Id == optionId) : null;
                    if (option is null)
                        await optionRepository.AddAsync(new TicketFieldOption { Id = Guid.NewGuid(), Ticketfieldid = fieldId, Name = choices[i].Name, Sortorder = i + 1 });
                    else
                        (option.Name, option.Sortorder) = (choices[i].Name, i + 1);
                }
            }
            return await SaveAsync();
        }

        // It starts with the first "to do" status and no moves; the editor builds it (TicketWorkflowBook.NewAsync).
        public async Task<ServiceResult<TicketSettingsDto>> AddTemplateAsync(NewTemplateRequest request)
        {
            var (_, problem) = await workflowBook.NewAsync(request.Name, null);
            return problem is not null ? Fail(problem) : await SaveAsync();
        }

        public async Task<ServiceResult<TicketSettingsDto>> SaveTemplateAsync(Guid id, SaveWorkflowRequest request)
        {
            var template = await workflowRepository.GetByIdAsync(id);
            if (template is null || template.Isdeleted || template.Projectid is not null)
                return Fail(Text.Of("workTracking.templateNotFound"), HttpStatusCode.NotFound);
            if (await workflowBook.SaveAsync(template, request) is { } problem)
                return Fail(problem);
            return ServiceResult<TicketSettingsDto>.Success(await BuildAsync());
        }

        public async Task<ServiceResult<TicketSettingsDto>> DeleteTemplateAsync(Guid id)
        {
            var template = await workflowRepository.GetByIdAsync(id);
            if (template is null || template.Isdeleted || template.Projectid is not null)
                return Fail(Text.Of("workTracking.templateNotFound"), HttpStatusCode.NotFound);
            // Projects have their own copies: a template going changes none of them.
            if (!await workflowRepository.AnyAsync(w => w.Id != id && w.Projectid == null && !w.Isdeleted))
                return Fail(Text.Of("workTracking.keepOneTemplate"));
            if (projectTemplateRepository.Where(t => t.Ticketworkflowid == id && !t.Isdeleted).Select(t => t.Name).FirstOrDefault() is string usedBy)
                return Fail(Text.Of("workTracking.templateUsedByProjectTemplate", new { name = usedBy }));
            // A company setup's type follows it: the projects sharing that setup work in it.
            var following = projectTypeRepository.Where(t => t.Ticketworkflowid == id).Select(t => t.Ticketsetupid).Distinct().ToList();
            if (setupRepository.Where(s => s.Projectid == null && !s.Isdeleted && following.Contains(s.Id)).Select(s => s.Name).FirstOrDefault() is string setupName)
                return Fail(Text.Of("workTracking.templateUsedBySetup", new { name = setupName }));
            template.Isdeleted = true;
            return await SaveAsync();
        }

        // ---- Project templates and categories (2026-11-06) ------------------------------------

        public async Task<ServiceResult<TicketSettingsDto>> SaveProjectTemplatesAsync(SaveProjectTemplatesRequest request)
        {
            var asked = request.Templates ?? [];
            if (asked.Count == 0)
                return Fail(Text.Of("workTracking.keepOneProjectTemplate"));
            var rows = (await projectTemplateRepository.GetAllAsync()).Where(t => !t.Isdeleted).ToList();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var flows = workflowRepository.Where(w => w.Projectid == null && !w.Isdeleted).Select(w => w.Id).ToHashSet();
            var types = typeRepository.Where(t => !t.Isdeleted).Select(t => t.Id).ToHashSet();
            var checkedRows = new List<(ProjectTemplate? Row, ProjectTemplateRequest Asked, string Name, ProjectTemplateFamily Family, List<Guid> Types, List<ProjectFeatureKind> Features)>();
            foreach (var item in asked)
            {
                var name = item.Name?.Trim() ?? string.Empty;
                if (name.Length is 0 or > 100)
                    return Fail(Text.Of("workTracking.projectTemplateName"));
                if (!names.Add(name))
                    return Fail(Text.Of("workTracking.twoProjectTemplates", new { name }));
                if (!Enum.TryParse<ProjectTemplateFamily>(item.Family, out var family) || !Enum.IsDefined(family))
                    return Fail(Text.Of("workTracking.projectTemplateFamily"));
                if (item.WorkflowId is not Guid flow || !flows.Contains(flow))
                    return Fail(Text.Of("workTracking.chooseTemplateWorkflow", new { name }));
                var typeIds = (item.TypeIds ?? []).Distinct().ToList();
                if (typeIds.Count == 0 || typeIds.Any(t => !types.Contains(t)))
                    return Fail(Text.Of("workTracking.chooseTemplateTypes", new { name }));
                if (ProjectFeatureRules.Read(item.Features) is not { } features)
                    return Fail(Text.Of("projects.featureNotFound"));
                if (ProjectFeatureRules.Problem(features, sprintRunning: false) is string cannot)
                    return Fail(Text.Of("workTracking.namedProblem", new { name, problem = cannot }));
                if ((item.Description?.Trim().Length ?? 0) > 500)
                    return Fail(Text.Of("workTracking.templateDescriptionTooLong"));
                var row = item.Id is Guid id ? rows.FirstOrDefault(r => r.Id == id) : null;
                if (item.Id is not null && row is null)
                    return Fail(Text.Of("workTracking.projectTemplateGone"), HttpStatusCode.Conflict);
                checkedRows.Add((row, item, name, family, typeIds, features));
            }
            foreach (var gone in rows.Where(r => asked.All(a => a.Id != r.Id)))
                gone.Isdeleted = true; // the projects made from it are their own
            for (var i = 0; i < checkedRows.Count; i++)
            {
                var (row, item, name, family, typeIds, features) = checkedRows[i];
                if (row is null)
                {
                    row = new ProjectTemplate { Id = Guid.NewGuid(), Createdat = DateTime.UtcNow };
                    await projectTemplateRepository.AddAsync(row);
                }
                (row.Name, row.Description, row.Family, row.Ticketworkflowid, row.Sortorder) =
                    (name, string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim(), family, item.WorkflowId!.Value, i + 1);
                var templateId = row.Id;
                foreach (var type in projectTemplateTypeRepository.Where(t => t.Projecttemplateid == templateId).ToList())
                    if (!typeIds.Contains(type.Tickettypeid))
                        projectTemplateTypeRepository.Delete(type);
                var hadTypes = projectTemplateTypeRepository.Where(t => t.Projecttemplateid == templateId).Select(t => t.Tickettypeid).ToList();
                foreach (var typeId in typeIds.Where(t => !hadTypes.Contains(t)))
                    await projectTemplateTypeRepository.AddAsync(new ProjectTemplateType { Projecttemplateid = templateId, Tickettypeid = typeId, Createdat = DateTime.UtcNow });
                var hadFeatures = projectTemplateFeatureRepository.Where(f => f.Projecttemplateid == templateId).ToList();
                foreach (var feature in hadFeatures.Where(f => !features.Contains(f.Feature)))
                    projectTemplateFeatureRepository.Delete(feature);
                foreach (var feature in features.Where(f => hadFeatures.All(h => h.Feature != f)))
                    await projectTemplateFeatureRepository.AddAsync(new ProjectTemplateFeature { Projecttemplateid = templateId, Feature = feature, Createdat = DateTime.UtcNow });
            }
            return await SaveAsync();
        }

        public async Task<ServiceResult<TicketSettingsDto>> SaveCategoriesAsync(SaveDefinitionsRequest request)
        {
            var rows = (await categoryRepository.GetAllAsync()).Where(c => !c.Isdeleted).ToList();
            var (items, problem) = Check(request, 100, Text.Of("workTracking.whatCategory"));
            if (problem is not null)
                return Fail(problem);
            if (items.Any(i => i.Detail?.Length > 500))
                return Fail(Text.Of("workTracking.categoryDescriptionTooLong"));
            // A category taken away leaves its projects without one.
            foreach (var gone in rows.Where(r => items.All(i => i.Id != r.Id)))
            {
                gone.Isdeleted = true;
                var goneId = gone.Id;
                foreach (var project in projectRepository.Where(p => p.Projectcategoryid == goneId).ToList())
                {
                    project.Projectcategoryid = null;
                    projectRepository.Update(project);
                }
            }
            foreach (var item in items)
            {
                var row = item.Id is Guid id ? rows.FirstOrDefault(r => r.Id == id) : null;
                if (item.Id is not null && row is null)
                    return Fail(Text.Of("workTracking.categoryGone"), HttpStatusCode.Conflict);
                var description = string.IsNullOrWhiteSpace(item.Detail) ? null : item.Detail;
                if (row is null)
                    await categoryRepository.AddAsync(new ProjectCategory { Id = Guid.NewGuid(), Name = item.Name, Description = description, Createdat = DateTime.UtcNow });
                else
                    (row.Name, row.Description) = (item.Name, description);
            }
            return await SaveAsync();
        }

        // ---- Company setups (2026-11-06): what shared-setup projects use -------------------------

        public async Task<ServiceResult<TicketSettingsDto>> SaveSetupsAsync(SaveSetupsRequest request)
        {
            var asked = request.Setups ?? [];
            var rows = (await setupRepository.GetAllAsync()).Where(s => !s.Isdeleted && s.Projectid == null).ToList();
            var types = typeRepository.Where(t => !t.Isdeleted && t.Projectid == null).ToList().ToDictionary(t => t.Id);
            var flows = workflowRepository.Where(w => !w.Isdeleted && w.Projectid == null).ToList().ToDictionary(w => w.Id);
            var fields = fieldRepository.Where(f => !f.Isdeleted && f.Projectid == null).Select(f => f.Id).ToHashSet();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in asked)
            {
                var name = item.Name?.Trim() ?? string.Empty;
                if (name.Length is 0 or > 200)
                    return Fail(Text.Of("workTracking.setupName"));
                if (!names.Add(name))
                    return Fail(Text.Of("workTracking.twoSetups", new { name }));
                var setupTypes = item.Types ?? [];
                if (setupTypes.Count == 0 || setupTypes.Select(t => t.TypeId).Distinct().Count() != setupTypes.Count)
                    return Fail(Text.Of("workTracking.setupTypes", new { name }));
                if (setupTypes.Any(t => !types.ContainsKey(t.TypeId) || !flows.ContainsKey(t.WorkflowId)))
                    return Fail(Text.Of("workTracking.setupPartsGone", new { name }));
                if ((item.Fields ?? []).Any(f => !fields.Contains(f.FieldId) || setupTypes.All(t => t.TypeId != f.TypeId)))
                    return Fail(Text.Of("workTracking.setupFieldWrong", new { name }));
                if (item.Id is Guid id && rows.All(r => r.Id != id))
                    return Fail(Text.Of("workTracking.setupGone"), HttpStatusCode.Conflict);
            }
            // A setup a project shares stays; a type leaves a shared setup, or changes its workflow, only when no ticket is in the way.
            foreach (var gone in rows.Where(r => asked.All(a => a.Id != r.Id)))
            {
                if (setups.ProjectsOf(gone.Id).Count is var sharing and > 0)
                    return Fail(sharing == 1
                        ? Text.Of("workTracking.setupSharedOne", new { name = gone.Name, count = sharing })
                        : Text.Of("workTracking.setupSharedMany", new { name = gone.Name, count = sharing }));
                gone.Isdeleted = true;
            }
            foreach (var item in asked)
            {
                var row = item.Id is Guid id ? rows.First(r => r.Id == id) : null;
                if (row is null)
                {
                    row = new TicketSetup { Id = Guid.NewGuid(), Createdat = DateTime.UtcNow };
                    await setupRepository.AddAsync(row);
                }
                (row.Name, row.Description) = (item.Name!.Trim(), string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim());
                var setupId = row.Id;
                var projects = item.Id is null ? [] : setups.ProjectsOf(setupId);
                var current = projectTypeRepository.Where(t => t.Ticketsetupid == setupId).ToList();
                foreach (var old in current)
                {
                    var wanted = item.Types!.FirstOrDefault(t => t.TypeId == old.Tickettypeid);
                    var typeId = old.Tickettypeid;
                    if (wanted is null || wanted.WorkflowId != old.Ticketworkflowid)
                    {
                        // The tickets of the type in the projects sharing it: none may be left outside its (new) workflow.
                        var allowed = wanted is null ? [] : StatusesOfFlow(flows[wanted.WorkflowId]);
                        var stuck = ticketRepository.Where(t => projects.Contains(t.Projectid) && !t.Isdeleted && t.Tickettypeid == typeId && !allowed.Contains(t.Ticketstatusid)).Count();
                        if (stuck > 0)
                            return Fail(wanted is null
                                ? stuck == 1
                                    ? Text.Of("workTracking.typeStaysOne", new { type = types.GetValueOrDefault(typeId)?.Name ?? Text.Of("workTracking.aType"), count = stuck, setup = row.Name })
                                    : Text.Of("workTracking.typeStaysMany", new { type = types.GetValueOrDefault(typeId)?.Name ?? Text.Of("workTracking.aType"), count = stuck, setup = row.Name })
                                : stuck == 1
                                    ? Text.Of("workTracking.ticketsOutsideOne", new { count = stuck, type = types.GetValueOrDefault(typeId)?.Name ?? Text.Of("workTracking.aTypeLower") })
                                    : Text.Of("workTracking.ticketsOutsideMany", new { count = stuck, type = types.GetValueOrDefault(typeId)?.Name ?? Text.Of("workTracking.aTypeLower") }));
                    }
                    if (wanted is null)
                    {
                        foreach (var field in setupFieldRepository.Where(f => f.Ticketsetupid == setupId && f.Tickettypeid == typeId).ToList())
                            setupFieldRepository.Delete(field);
                        projectTypeRepository.Delete(old);
                    }
                    else if (wanted.WorkflowId != old.Ticketworkflowid)
                    {
                        old.Ticketworkflowid = wanted.WorkflowId;
                        projectTypeRepository.Update(old);
                    }
                }
                foreach (var added in item.Types!.Where(t => current.All(c => c.Tickettypeid != t.TypeId)))
                    await projectTypeRepository.AddAsync(new TicketSetupType { Ticketsetupid = setupId, Tickettypeid = added.TypeId, Ticketworkflowid = added.WorkflowId, Createdat = DateTime.UtcNow });
                var wantedFields = item.Fields ?? [];
                var nowFields = setupFieldRepository.Where(f => f.Ticketsetupid == setupId).ToList();
                foreach (var field in nowFields.Where(f => wantedFields.All(w => w.TypeId != f.Tickettypeid || w.FieldId != f.Ticketfieldid)))
                    setupFieldRepository.Delete(field);
                for (var i = 0; i < wantedFields.Count; i++)
                {
                    var w = wantedFields[i];
                    if (nowFields.FirstOrDefault(f => f.Tickettypeid == w.TypeId && f.Ticketfieldid == w.FieldId) is { } kept)
                    {
                        (kept.Isrequired, kept.Sortorder) = (w.Required, i);
                        setupFieldRepository.Update(kept);
                    }
                    else
                        await setupFieldRepository.AddAsync(new TicketSetupField
                        {
                            Ticketsetupid = setupId, Tickettypeid = w.TypeId, Ticketfieldid = w.FieldId, Isrequired = w.Required, Sortorder = i, Createdat = DateTime.UtcNow
                        });
                }
            }
            return await SaveAsync();
        }

        private HashSet<Guid> StatusesOfFlow(TicketWorkflow flow)
        {
            var flowId = flow.Id;
            return TicketFlow.StatusesOf(flow, transitionRepository.Where(t => t.Ticketworkflowid == flowId).ToList()).ToHashSet();
        }

        private List<SetupSettingDto> SetupsOf()
        {
            var setupRows = setupRepository.Where(s => !s.Isdeleted && s.Projectid == null).OrderBy(s => s.Name).ToList();
            var ids = setupRows.Select(s => s.Id).ToList();
            var typesOf = projectTypeRepository.Where(t => ids.Contains(t.Ticketsetupid)).ToList().ToLookup(t => t.Ticketsetupid);
            var fieldsOf = setupFieldRepository.Where(f => ids.Contains(f.Ticketsetupid)).ToList().ToLookup(f => f.Ticketsetupid);
            return setupRows.Select(s => new SetupSettingDto
            {
                Id = s.Id,
                Name = s.Name,
                Description = s.Description,
                Types = typesOf[s.Id].Select(t => new SetupTypeDto { TypeId = t.Tickettypeid, WorkflowId = t.Ticketworkflowid }).ToList(),
                Fields = fieldsOf[s.Id].OrderBy(f => f.Sortorder).Select(f => new SetupFieldDto { TypeId = f.Tickettypeid, FieldId = f.Ticketfieldid, Required = f.Isrequired }).ToList(),
                Projects = setups.ProjectsOf(s.Id).Count
            }).ToList();
        }

        // ---- Rules ---------------------------------------------------------------------------

        private sealed record Item(Guid? Id, string Name, string? Detail, List<DefinitionItemRequest>? Options, bool? Passive, List<AssigneeRequest>? Notify);

        // A list's names: given, at most so long, each once (whatever their case).
        private static (List<Item> Items, string? Problem) Check(SaveDefinitionsRequest request, int maxLength, string what)
        {
            var items = new List<Item>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in request.Items ?? [])
            {
                var name = row.Name?.Trim() ?? string.Empty;
                if (name.Length == 0)
                    return (items, Text.Of("workTracking.nameEvery", new { what }));
                if (name.Length > maxLength)
                    return (items, Text.Of("workTracking.nameTooLong", new { what, max = maxLength }));
                if (!names.Add(name))
                    return (items, Text.Of("workTracking.twoCalled", new { name }));
                items.Add(new Item(row.Id, name, row.Detail?.Trim(), row.Options, row.Passive, row.Notify));
            }
            return (items, null);
        }

        // The statuses' notify lists as the page shows their rows (denied ones last), by list.
        private async Task<Dictionary<Guid, List<FlowAssigneeDto>>> NotifyRowsAsync(IEnumerable<TicketStatus> statuses)
        {
            var lists = statuses.Where(s => s.Notifyassignmentid != null).Select(s => s.Notifyassignmentid!.Value).Distinct().ToList();
            if (lists.Count == 0)
                return [];
            var org = await organization.GetAsync();
            var assignees = Assignees.OrganizationOnly(org.Users, org.Positions, org.Departments);
            return assigneeRepository.Where(a => lists.Contains(a.Assignmentid)).ToList().GroupBy(a => a.Assignmentid)
                .ToDictionary(g => g.Key, g => g.OrderBy(a => a.Isexcluded).ThenBy(a => a.Createdat).Select(assignees.Target).ToList());
        }

        // Status → how many workflows (templates and projects', not deleted ones) have it.
        private Dictionary<Guid, int> WorkflowsPerStatus()
        {
            var flows = workflowRepository.Where(w => !w.Isdeleted).ToList();
            var ids = flows.Select(f => f.Id).ToList();
            var transitions = transitionRepository.Where(t => ids.Contains(t.Ticketworkflowid)).ToList().ToLookup(t => t.Ticketworkflowid);
            return flows.SelectMany(f => TicketFlow.StatusesOf(f, transitions[f.Id])).GroupBy(s => s).ToDictionary(g => g.Key, g => g.Count());
        }

        private async Task<ServiceResult<TicketSettingsDto>> SaveAsync()
        {
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<TicketSettingsDto>.Success(await BuildAsync());
        }

        private async Task<TicketSettingsDto> BuildAsync()
        {
            var statuses = (await statusRepository.GetAllAsync()).ToDictionary(s => s.Id);
            int Place(Guid statusId) => statuses.TryGetValue(statusId, out var s) ? (int)s.Category : 3;
            var projectsPerType = projectTypeRepository.Where(_ => true).GroupBy(t => t.Tickettypeid).Select(g => new { g.Key, Count = g.Count() }).ToList().ToDictionary(x => x.Key, x => x.Count);
            var ticketsPerPriority = ticketRepository.Where(t => !t.Isdeleted && t.Ticketpriorityid != null).GroupBy(t => t.Ticketpriorityid!.Value)
                .Select(g => new { g.Key, Count = g.Count() }).ToList().ToDictionary(x => x.Key, x => x.Count);
            var linksPerType = linkRepository.Where(_ => true).GroupBy(l => l.Ticketlinktypeid).Select(g => new { g.Key, Count = g.Count() }).ToList().ToDictionary(x => x.Key, x => x.Count);
            var valuesPerField = valueRepository.Where(_ => true).GroupBy(v => v.Ticketfieldid).Select(g => new { g.Key, Count = g.Count() }).ToList().ToDictionary(x => x.Key, x => x.Count);
            var inFlows = WorkflowsPerStatus();
            var templates = workflowRepository.Where(w => w.Projectid == null && !w.Isdeleted).OrderBy(w => w.Name).ToList();
            var templateIds = templates.Select(t => t.Id).ToList();
            var transitions = transitionRepository.Where(t => templateIds.Contains(t.Ticketworkflowid)).ToList().ToLookup(t => t.Ticketworkflowid);
            var who = await moveRights.WhoAsync(transitions.SelectMany(g => g).ToList());
            var places = placeRepository.Where(p => templateIds.Contains(p.Ticketworkflowid)).ToList().ToLookup(p => p.Ticketworkflowid);
            var options = (await optionRepository.GetAllAsync()).Where(o => !o.Isdeleted).ToList();
            var notifyRows = await NotifyRowsAsync(statuses.Values);

            return new TicketSettingsDto
            {
                Types = (await typeRepository.GetAllAsync()).Where(t => !t.Isdeleted && t.Projectid == null).OrderBy(t => t.Sortorder).ThenBy(t => t.Name)
                    .Select(t => new DefinitionTypeDto { Id = t.Id, Name = t.Name, Kind = t.Kind.ToString(), InUse = projectsPerType.GetValueOrDefault(t.Id) }).ToList(),
                Priorities = (await priorityRepository.GetAllAsync()).Where(p => !p.Isdeleted).OrderBy(p => p.Sortorder).ThenBy(p => p.Name)
                    .Select(p => new DefinitionItemDto { Id = p.Id, Name = p.Name, InUse = ticketsPerPriority.GetValueOrDefault(p.Id) }).ToList(),
                Resolutions = ResolutionItems(),
                Statuses = statuses.Values.Where(s => !s.Isdeleted && s.Projectid == null).OrderBy(s => s.Category).ThenBy(s => s.Name)
                    .Select(s => new DefinitionItemDto
                    {
                        Id = s.Id,
                        Name = s.Name,
                        Detail = s.Category.ToString(),
                        InUse = inFlows.GetValueOrDefault(s.Id),
                        IsPassive = s.Ispassive,
                        Notify = s.Notifyassignmentid is Guid list ? notifyRows.GetValueOrDefault(list) ?? [] : []
                    }).ToList(),
                Workflows = templates.Select(f => new SettingsWorkflowDto
                {
                    Id = f.Id,
                    Name = f.Name,
                    InitialStatusId = f.Initialstatusid,
                    Moves = transitions[f.Id].OrderBy(t => t.Fromstatusid is not null).ThenBy(t => Place(t.Tostatusid))
                        .Select(t => SettingsMoveDto.Of(t, who)).ToList(),
                    Places = places[f.Id].Select(SettingsPlaceDto.Of).ToList()
                }).ToList(),
                WhoChoices = who.Choices,
                AllStatuses = statuses.Values.OrderBy(s => s.Category).ThenBy(s => s.Name).Select(SettingsStatusDto.Of).ToList(),
                LinkTypes = (await linkTypeRepository.GetAllAsync()).Where(l => !l.Isdeleted).OrderBy(l => l.Outwardname)
                    .Select(l => new DefinitionItemDto { Id = l.Id, Name = l.Outwardname, Detail = l.Inwardname, InUse = linksPerType.GetValueOrDefault(l.Id) }).ToList(),
                Fields = (await fieldRepository.GetAllAsync()).Where(f => !f.Isdeleted && f.Projectid == null).OrderBy(f => f.Name)
                    .Select(f => new DefinitionItemDto
                    {
                        Id = f.Id,
                        Name = f.Name,
                        Detail = f.Datatype.ToString(),
                        InUse = valuesPerField.GetValueOrDefault(f.Id),
                        Options = options.Where(o => o.Ticketfieldid == f.Id).OrderBy(o => o.Sortorder).Select(o => new TicketOptionDto { Id = o.Id, Name = o.Name }).ToList()
                    }).ToList(),
                ProjectTemplates = ProjectTemplatesOf(),
                Setups = SetupsOf(),
                Categories = CategoriesOf(),
                AllFeatures = ProjectFeatureRules.All.Select(f => f.ToString()).ToList()
            };
        }

        private List<ProjectTemplateSettingDto> ProjectTemplatesOf()
        {
            var typesOf = projectTemplateTypeRepository.Where(_ => true).ToList().ToLookup(t => t.Projecttemplateid);
            var featuresOf = projectTemplateFeatureRepository.Where(_ => true).ToList().ToLookup(f => f.Projecttemplateid);
            return projectTemplateRepository.Where(t => !t.Isdeleted).ToList()
                .OrderBy(t => t.Family).ThenBy(t => t.Sortorder).ThenBy(t => t.Name)
                .Select(t => new ProjectTemplateSettingDto
                {
                    Id = t.Id,
                    Name = t.Name,
                    Description = t.Description,
                    Family = t.Family.ToString(),
                    WorkflowId = t.Ticketworkflowid,
                    TypeIds = typesOf[t.Id].Select(x => x.Tickettypeid).ToList(),
                    Features = ProjectFeatureRules.All.Where(f => featuresOf[t.Id].Any(x => x.Feature == f)).Select(f => f.ToString()).ToList()
                }).ToList();
        }

        private List<DefinitionItemDto> CategoriesOf()
        {
            var projects = projectRepository.Where(p => !p.Isdeleted && p.Projectcategoryid != null).GroupBy(p => p.Projectcategoryid!.Value)
                .Select(g => new { g.Key, Count = g.Count() }).ToList().ToDictionary(x => x.Key, x => x.Count);
            return categoryRepository.Where(c => !c.Isdeleted).OrderBy(c => c.Name).ToList()
                .Select(c => new DefinitionItemDto { Id = c.Id, Name = c.Name, Detail = c.Description ?? string.Empty, InUse = projects.GetValueOrDefault(c.Id) })
                .ToList();
        }

        private List<DefinitionItemDto> ResolutionItems()
        {
            var used = ticketRepository.Where(t => !t.Isdeleted && t.Ticketresolutionid != null).GroupBy(t => t.Ticketresolutionid!.Value)
                .Select(g => new { g.Key, Count = g.Count() }).ToList().ToDictionary(g => g.Key, g => g.Count);
            return resolutionRepository.Where(r => !r.Isdeleted).OrderBy(r => r.Sortorder).ThenBy(r => r.Name).ToList()
                .Select(r => new DefinitionItemDto { Id = r.Id, Name = r.Name, InUse = used.GetValueOrDefault(r.Id) }).ToList();
        }

        private static ServiceResult<TicketSettingsDto> Fail(string message, HttpStatusCode status = HttpStatusCode.BadRequest) =>
            ServiceResult<TicketSettingsDto>.Fail(message, status);
    }
}
