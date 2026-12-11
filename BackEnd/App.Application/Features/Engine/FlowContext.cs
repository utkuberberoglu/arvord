using App.Application.Features.Processes;
using App.Domain.Entities;
using App.Sdk;

namespace App.Application.Features.Engine
{
    // The adapter between the core and the SDK contract: process code sees these read-only views,
    // never entities. They are built from data the engine has already loaded.

    internal sealed class FlowContext(
        Guid instanceId,
        Guid templateId,
        Guid stepId,
        Guid? actionId,
        PersonInfo initiator,
        PersonInfo actor,
        DateTime utcNow,
        IOrganizationView organization,
        IProcessData data,
        IProductTables tables,
        App.Application.Features.Assignments.ITaskPeople taskPeople,
        CancellationToken cancellationToken,
        ArrivedBy? arrivedBy = null,
        Guid runStepId = default) : IFlowContext
    {
        public Guid InstanceId { get; } = instanceId;
        public Guid TemplateId { get; } = templateId;
        public Guid StepId { get; } = stepId;
        public Guid? ActionId { get; } = actionId;
        public Guid RunStepId { get; } = runStepId;
        public PersonInfo Initiator { get; } = initiator;
        public PersonInfo Actor { get; } = actor;
        public ArrivedBy? ArrivedBy { get; } = arrivedBy;
        public DateTime UtcNow { get; } = utcNow;
        public IOrganizationView Organization { get; } = organization;
        public IProcessData Data { get; } = data;
        public CancellationToken CancellationToken { get; } = cancellationToken;

        public IQueryable<T> Query<T>() where T : class => tables.Query<T>();

        public TForm? FormOf<TForm>(Guid instanceId) where TForm : class => tables.FormOf<TForm>(instanceId);

        // Process code is called synchronously (as Query and FormOf read): the one rule's answer is waited for here. The API
        // has no synchronization context, so waiting cannot deadlock; the call holds its thread only for this read.
        public IReadOnlyList<WaitingStep> WaitingSteps(IEnumerable<Guid> instanceIds) =>
            taskPeople.WaitingStepsAsync(instanceIds.ToList(), Organization, UtcNow).GetAwaiter().GetResult();
    }

    /// <summary>The organization as process code may ask about it; deleted people and positions are left out.</summary>
    internal sealed class OrganizationView(List<User> users, List<Position> positions, List<Department> departments) : IOrganizationView
    {
        public PersonInfo? FindPerson(Guid personId)
        {
            var user = users.FirstOrDefault(u => u.Id == personId && !u.Isdeleted);
            return user is null ? null : Describe(user);
        }

        public IReadOnlyList<PersonInfo> ManagersOf(Guid personId)
        {
            var user = users.FirstOrDefault(u => u.Id == personId && !u.Isdeleted);
            var position = PositionOf(user);
            return position?.Managerpositionid is Guid managerPosition ? PeopleInPosition(managerPosition) : [];
        }

        public IReadOnlyList<PersonInfo> PeopleInPosition(Guid positionId) =>
            users.Where(u => !u.Isdeleted && u.Positionid == positionId && PositionOf(u) is not null).Select(Describe).ToList();

        public IReadOnlyList<PersonInfo> PeopleInDepartment(Guid departmentId) =>
            users.Where(u => !u.Isdeleted && PositionOf(u)?.Departmentid == departmentId).Select(Describe).ToList();

        public PersonInfo Describe(User user)
        {
            var position = PositionOf(user);
            var department = departments.FirstOrDefault(d => d.Id == position?.Departmentid && !d.Isdeleted);
            return new PersonInfo(
                user.Id,
                $"{user.Firstname} {user.Lastname}",
                user.Email,
                position?.Id,
                position?.Name,
                department?.Id,
                department?.Name);
        }

        private Position? PositionOf(User? user) =>
            user is null ? null : positions.FirstOrDefault(p => p.Id == user.Positionid && !p.Isdeleted);
    }
}
