using App.Application.Features.Assignments;
using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Features.TemplateWorkflows.Create;
using App.Application.Features.TemplateWorkflowSteps.Create;
using App.Application.Features.Versions;
using App.Domain.Entities;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace App.Testing
{
    /// <summary>Who a step or a list names, as the designer's picker sends it (AssigneeTypes).</summary>
    public static class Who
    {
        public static AssigneeRequest Everyone => new("Everyone", null, null, null);
        public static AssigneeRequest Initiator => new("Initiator", null, null, null);
        public static AssigneeRequest InitiatorManager => new("InitiatorManager", null, null, null);
        public static AssigneeRequest Person(Guid userId, bool excluded = false) => new("User", userId, null, null, excluded);
        public static AssigneeRequest Position(Guid positionId, bool excluded = false) => new("Position", null, positionId, null, excluded);
        public static AssigneeRequest Department(Guid departmentId, bool excluded = false) => new("Department", null, null, departmentId, excluded);
        public static AssigneeRequest DepartmentTree(Guid departmentId) => new("DepartmentTree", null, null, departmentId);
        public static AssigneeRequest DepartmentManager(Guid departmentId) => new("DepartmentManager", null, null, departmentId);
    }

    /// <summary>
    /// A process designed through the designer's own endpoints, by a person who may design (every call answers with the
    /// whole design, kept here): steps and actions are found by their names, as a designer sees them.
    /// </summary>
    public sealed class ProcessDesign
    {
        private readonly Api api;

        public DesignDto Design { get; private set; }
        public Guid Id => Design.Id;
        public string Name => Design.Name;

        private ProcessDesign(Api api, DesignDto design)
        {
            this.api = api;
            Design = design;
        }

        /// <summary>A new process (named name + a unique mark); it has its Start step, open to everyone.</summary>
        public static async Task<ProcessDesign> CreateAsync(Person designer, string name, bool isReport = false, bool isBackground = false) =>
            new(designer.Api, (await designer.Api.Post<DesignDto>("api/Design/Processes",
                new SaveProcessRequest($"{name} {ApiHost.Unique()}", isReport, isBackground))).Ok());

        /// <summary>
        /// A new process with a fixed Id - the one a test's own process code is bound to ([Process("...")]) - named name + a
        /// unique mark, its Start step open to everyone as a new process's is. Made through the design tables' own endpoints:
        /// the designer gives a new process an Id of its own. One per test API (the Id is the code's). startId: the Start
        /// step's Id when the code names it too ([StepExit("...")]); otherwise a new one.
        /// </summary>
        public static async Task<ProcessDesign> CreateWithIdAsync(Person designer, Guid id, string name, Guid? startId = null)
        {
            var now = DateTime.UtcNow;
            (await designer.Api.Post<JsonElement>("api/TemplateWorkflows",
                new CreateTemplateWorkflowRequest(id, $"{name} {ApiHost.Unique()}", false, now, null))).Ok();
            (await designer.Api.Post<JsonElement>("api/TemplateWorkflowSteps",
                new CreateTemplateWorkflowStepRequest(startId ?? Guid.NewGuid(), id, "Start", WorkflowStepTypes.Start, 0, now))).Ok();
            var design = new ProcessDesign(designer.Api, (await designer.Api.Get<DesignDto>($"api/Design/Processes/{id}")).Ok());
            return await design.AssignAsync("Start", Who.Everyone);
        }

        /// <summary>
        /// A field with a fixed Id - the one a test's form class names ([Field("...")]) - shown on the steps there are now as a
        /// new field is (FieldModes.DefaultFor); table: the Table field it is a column of (a column has no modes of its own).
        /// Written to the design's table directly: the page designer gives a new field an Id of its own. Before Save version.
        /// </summary>
        public async Task<ProcessDesign> AddFieldWithIdAsync(ApiHost host, Guid id, string code, string label, string dataType, Guid? table = null)
        {
            using (var scope = host.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var now = DateTime.UtcNow;
                var order = await db.Set<TemplateWorkflowField>().CountAsync(f => f.Templateworkflowid == Id && f.Parentfieldid == table);
                db.Set<TemplateWorkflowField>().Add(new TemplateWorkflowField
                {
                    Id = id,
                    Templateworkflowid = Id,
                    Code = code,
                    Label = label,
                    Datatype = dataType,
                    Sortorder = order,
                    Createdat = now,
                    Parentfieldid = table
                });
                if (table is null)
                    foreach (var node in Design.Nodes)
                        db.Set<TemplateWorkflowStepField>().Add(new TemplateWorkflowStepField
                        {
                            Templateworkflowstepid = node.TemplateStepId,
                            Templateworkflowfieldid = id,
                            Mode = FieldModes.DefaultFor(node.StepType),
                            Createdat = now
                        });
                await db.SaveChangesAsync();
            }
            return await ReloadAsync();
        }

        public FlowNodeDto Start => Design.Nodes.Single(n => n.StepType == "Start");

        public FlowNodeDto Step(string name) => Design.Nodes.SingleOrDefault(n => n.Name == name)
            ?? throw new InvalidOperationException($"{Name} has no step \"{name}\" (it has {string.Join(", ", Design.Nodes.Select(n => n.Name))}).");

        public FlowActionDto Action(string step, string action) => Step(step).Actions.SingleOrDefault(a => a.Name == action)
            ?? throw new InvalidOperationException($"Step \"{step}\" of {Name} has no action \"{action}\".");

        public async Task<ProcessDesign> AddActionAsync(string step, string action, bool? hideOnFirstVisit = null, bool? hideOnRevisit = null) =>
            Use((await api.Post<DesignDto>($"api/Design/Steps/{Step(step).TemplateStepId}/Actions",
                new SaveActionRequest(action, hideOnFirstVisit, hideOnRevisit))).Ok());

        /// <summary>A path from the step's action to a new Task step, assigned to the given targets (none: unassigned).</summary>
        public async Task<ProcessDesign> AddPathToNewStepAsync(string step, string action, string newStep, params AssigneeRequest[] assignees) =>
            Use((await api.Post<DesignDto>($"api/Design/Actions/{Action(step, action).ActionId}/Paths",
                new AddPathRequest(null, newStep, "Task", assignees.Length > 0 ? [.. assignees] : null))).Ok());

        public async Task<ProcessDesign> AddPathAsync(string step, string action, string toStep) =>
            Use((await api.Post<DesignDto>($"api/Design/Actions/{Action(step, action).ActionId}/Paths",
                new AddPathRequest(Step(toStep).TemplateStepId, null, null))).Ok());

        /// <summary>The step's whole assignment list (on Start: who may start); empty: nobody.</summary>
        public Task<Answer<DesignDto>> TryAssignAsync(string step, params AssigneeRequest[] assignees) =>
            api.Put<DesignDto>($"api/Design/Steps/{Step(step).TemplateStepId}", new SaveStepRequest(step, [.. assignees]));

        public async Task<ProcessDesign> AssignAsync(string step, params AssigneeRequest[] assignees) => Use((await TryAssignAsync(step, assignees)).Ok());

        public Task<Answer<DesignDto>> TrySaveVersionAsync() => api.Post<DesignDto>($"api/Design/Processes/{Id}/Versions");

        public async Task<ProcessVersionsDto> VersionsAsync() => (await api.Get<ProcessVersionsDto>($"api/Versions/Process/{Id}")).Ok();

        public Task<Answer<ProcessVersionsDto>> TrySetStateAsync(string status, Guid? versionId) =>
            api.Put<ProcessVersionsDto>($"api/Versions/Process/{Id}/State", new SetProcessStateRequest(status, versionId));

        /// <summary>Saves a version of the design and makes it the one new processes start with (the process goes live).</summary>
        public async Task<VersionDto> GoLiveAsync()
        {
            Use((await TrySaveVersionAsync()).Ok());
            var latest = Latest(await VersionsAsync());
            (await TrySetStateAsync("Active", latest.Id)).Ok();
            return latest;
        }

        /// <summary>The newest saved version (v1, v2 ... by number).</summary>
        public static VersionDto Latest(ProcessVersionsDto versions) =>
            versions.Versions.OrderByDescending(v => int.TryParse(v.Label.TrimStart('v'), out var n) ? n : 0).First();

        public async Task<ProcessDesign> ReloadAsync() => Use((await api.Get<DesignDto>($"api/Design/Processes/{Id}")).Ok());

        private ProcessDesign Use(DesignDto design)
        {
            Design = design;
            return this;
        }
    }
}
