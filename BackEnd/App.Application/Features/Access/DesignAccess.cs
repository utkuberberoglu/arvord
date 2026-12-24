using App.Application.Contracts.Persistence;
using App.Application.Texts;
using App.Domain.Entities;

namespace App.Application.Features.Access
{
    /// <summary>What a design request is about: the process itself, or a part of it found by its own Id.</summary>
    public enum DesignTarget
    {
        /// <summary>A new process: the general rule of workflow.design.</summary>
        General,
        /// <summary>At least one process (the Design list opens; it shows only those).</summary>
        Any,
        Process,
        Step,
        Action,
        Path,
        Field,
        Schedule,
        /// <summary>A step's sub-process row (TemplateWorkflowRelations).</summary>
        SubProcess
    }

    /// <summary>
    /// "May the caller design this?" (workflow.design per process; user decision 2026-10-04). A request names a
    /// process, a step, an action, a path or a field; this finds the process and asks the one permission rule
    /// (Grants.Has, where an administrator always may). General: the Design list and creating a process.
    /// </summary>
    public interface IDesignAccess
    {
        Task<bool> CanDesignAsync(DesignTarget target, Guid? id);

        /// <summary>Whether the caller may design at least one process (the Design screen opens).</summary>
        Task<bool> CanDesignAnyAsync();

        /// <summary>The processes the caller may design (the Design list shows these).</summary>
        Task<IReadOnlySet<Guid>> DesignableAsync();

        /// <summary>
        /// The caller's design rights over every process and step at once, for the lists of the design tables (the
        /// scaffold endpoints): deleted processes included, which the Design list leaves out.
        /// </summary>
        Task<DesignRights> RightsAsync();
    }

    /// <summary>Whether the caller may design a process, or the process a step belongs to (one reading of the rules and the steps).</summary>
    public sealed class DesignRights(Func<Guid, bool> mayDesign, IReadOnlyDictionary<Guid, Guid> processOfStep)
    {
        public bool Process(Guid processId) => mayDesign(processId);

        public bool Step(Guid stepId) => processOfStep.TryGetValue(stepId, out var processId) && mayDesign(processId);
    }

    public class DesignAccess(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IPermissionResolver permissionResolver,
        ITemplateWorkflowRepository templateRepository,
        ITemplateWorkflowStepRepository stepRepository,
        ITemplateWorkflowStepActionRepository actionRepository,
        ITemplateWorkflowTransitionRepository pathRepository,
        IGenericRepository<TemplateWorkflowField> fieldRepository,
        IGenericRepository<TemplateWorkflowSchedule> scheduleRepository,
        IGenericRepository<TemplateWorkflowRelation> relationRepository) : IDesignAccess
    {
        /// <summary>The answer to a caller who may not design what they asked about (403).</summary>
        public static string NotAllowed => Text.Of("access.cannotDesign");

        public async Task<bool> CanDesignAsync(DesignTarget target, Guid? id)
        {
            if (await CallerAsync() is not { } user)
                return false;
            if (target == DesignTarget.Any)
                return await CanDesignAnyAsync();
            var grants = await permissionResolver.LoadAsync();
            if (target == DesignTarget.General)
                return grants.Has(user, PermissionCodes.WorkflowDesign);
            return id is Guid partId && ProcessOf(target, partId) is Guid processId
                && grants.Has(user, PermissionCodes.WorkflowDesign, processId);
        }

        public async Task<bool> CanDesignAnyAsync() =>
            (await CallerAsync() is { } user && (await permissionResolver.LoadAsync()).Has(user, PermissionCodes.WorkflowDesign))
            || (await DesignableAsync()).Count > 0;

        public async Task<IReadOnlySet<Guid>> DesignableAsync()
        {
            if (await CallerAsync() is not { } user)
                return new HashSet<Guid>();
            var grants = await permissionResolver.LoadAsync();
            return (await templateRepository.GetAllAsync())
                .Where(t => !t.Isdeleted && grants.Has(user, PermissionCodes.WorkflowDesign, t.Id))
                .Select(t => t.Id).ToHashSet();
        }

        public async Task<DesignRights> RightsAsync()
        {
            var user = await CallerAsync();
            var grants = await permissionResolver.LoadAsync();
            var processOfStep = stepRepository.Where(_ => true).Select(s => new { s.Id, s.Templateworkflowid })
                .ToDictionary(s => s.Id, s => s.Templateworkflowid);
            return new DesignRights(processId => user is not null && grants.Has(user, PermissionCodes.WorkflowDesign, processId), processOfStep);
        }

        // The process a part belongs to (null: not found).
        private Guid? ProcessOf(DesignTarget target, Guid id) => target switch
        {
            DesignTarget.Process => id,
            DesignTarget.Step => StepProcess(id),
            DesignTarget.Action => actionRepository.Where(a => a.Id == id).Select(a => (Guid?)a.Templateworkflowstepid).FirstOrDefault() is Guid step ? StepProcess(step) : null,
            DesignTarget.Path => pathRepository.Where(p => p.Id == id).Select(p => (Guid?)p.Fromstepid).FirstOrDefault() is Guid from ? StepProcess(from) : null,
            DesignTarget.Field => fieldRepository.Where(f => f.Id == id).Select(f => (Guid?)f.Templateworkflowid).FirstOrDefault(),
            DesignTarget.Schedule => scheduleRepository.Where(s => s.Id == id).Select(s => (Guid?)s.Templateworkflowstepactionid).FirstOrDefault() is Guid action
                ? ProcessOf(DesignTarget.Action, action) : null,
            DesignTarget.SubProcess => relationRepository.Where(r => r.Id == id).Select(r => (Guid?)r.Parenttemplateworkflowstepid).FirstOrDefault() is Guid parent
                ? StepProcess(parent) : null,
            _ => null
        };

        private Guid? StepProcess(Guid stepId) =>
            stepRepository.Where(s => s.Id == stepId).Select(s => (Guid?)s.Templateworkflowid).FirstOrDefault();

        private async Task<User?> CallerAsync() =>
            currentUser.UserId is Guid id && await userRepository.GetByIdAsync(id) is { Isdeleted: false } user ? user : null;
    }
}
