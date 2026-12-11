using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Processes;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Globalization;
using System.Net;

namespace App.Application.Features.Projects
{
    /// <summary>Why something was not done in the work tracker (a ticket not written, a sprint not changed), as the screen shows it.</summary>
    public sealed record TicketProblem(string Message, HttpStatusCode Status = HttpStatusCode.BadRequest);

    /// <summary>What a ticket moving to another project becomes there: a type that project uses (the same kind) and a status of that type's workflow there.</summary>
    public sealed record TicketRelocation(Guid TypeId, Guid StatusId);

    /// <summary>What a new ticket is opened with.</summary>
    public sealed record NewTicket(Guid TypeId, string? Title, string? Description, Guid? PriorityId, Guid? OwnerId, Guid? ParentId, Guid? SprintId = null,
        IReadOnlyDictionary<Guid, string?>? Fields = null);

    /// <summary>The fields of a ticket a request may set, by the names the API takes (one field a request).</summary>
    public static class TicketFields
    {
        public const string Title = "title";
        public const string Description = "description";
        public const string Priority = "priority";
        public const string Owner = "owner";
        public const string Parent = "parent";
        public const string DueDate = "duedate";
        /// <summary>The sprint it is in (an Id); empty: the backlog.</summary>
        public const string Sprint = "sprint";
        /// <summary>Its story points (a number); empty: none.</summary>
        public const string Points = "points";
        /// <summary>Its type (an Id): another type of the same kind the project uses, whose workflow has the ticket's status.</summary>
        public const string Type = "type";
        /// <summary>Its estimate ("1h 30m", "90"); empty: none.</summary>
        public const string Estimate = "estimate";
        /// <summary>How it ended (an Id of the company's resolutions): only while it is in a Done status.</summary>
        public const string Resolution = "resolution";
        /// <summary>The day work starts (yyyy-MM-dd); empty: none.</summary>
        public const string StartDate = "startdate";
        /// <summary>Flagged ("true" / "false").</summary>
        public const string Flagged = "flagged";
        /// <summary>The time still needed ("1h 30m"); empty: the estimate less the time logged.</summary>
        public const string Remaining = "remaining";
        /// <summary>Where it happens: rich text like the description.</summary>
        public const string Environment = "environment";
        /// <summary>A custom field's value: "field:" and the field's Id (TicketValues.Read says what the value is).</summary>
        public const string FieldPrefix = "field:";
    }

    /// <summary>
    /// The one gate a ticket is written through (like StockBook for stock): opening it (its number), changing a field,
    /// moving it (its status, its place), removing it - and, with every write, its history row. Screen services decide
    /// who may ask; the rules of the data are here. Each call is one transaction, under the ticket's lock (opening and
    /// ordering: the project's), so numbers never collide and a change is always made on the ticket as it is now.
    /// </summary>
    public interface ITicketBook
    {
        Task<(ProjectTicket? Ticket, TicketProblem? Problem)> OpenAsync(Project project, NewTicket values, User actor);

        /// <summary>Sets one field (TicketFields); the value is text: an Id, a day (yyyy-MM-dd), or the text itself; null clears it.</summary>
        Task<TicketProblem?> SetAsync(Project project, Guid ticketId, string? field, string? value, User actor);

        /// <summary>
        /// Takes a transition (null: the status stays) and, when neighbours are given, puts the ticket between them (the
        /// one above, the one below; either may be missing).
        /// </summary>
        Task<TicketProblem?> MoveAsync(Project project, Guid ticketId, Guid? transitionId, Guid? aboveId, Guid? belowId, User actor);

        /// <summary>
        /// Puts the ticket in a sprint (null: the backlog; without Sprints the ticket keeps its sprint) and, when neighbours
        /// are given, between them - the backlog's drag: where a ticket is planned and its place there, in one change.
        /// </summary>
        Task<TicketProblem?> PlanAsync(Project project, Guid ticketId, Guid? sprintId, Guid? aboveId, Guid? belowId, User actor);

        /// <summary>
        /// Moves a sprint's tickets on - to another sprint, or (null) the backlog - each as a change of its own, all or
        /// none. Completing a sprint moves its unfinished tickets (the finished ones stay in it); removing a sprint
        /// moves every ticket (everyTicket), removed ones too, so that nothing points at it. The changes carry the moment
        /// given (at): the one the sprint stores, so that its reports tell what the completion moved (SprintHistory).
        /// </summary>
        Task<TicketProblem?> LeaveSprintAsync(Project project, Guid sprintId, Guid? toSprintId, bool everyTicket, User actor, DateTime at);

        /// <summary>Removes the ticket (soft). A ticket with child tickets is not removed.</summary>
        Task<TicketProblem?> DeleteAsync(Project project, Guid ticketId, User actor);

        /// <summary>Who watches the ticket: people (they hear of its comments) who may browse the project - others drop out. Empty: nobody.</summary>
        Task<TicketProblem?> SetWatchersAsync(Project project, Guid ticketId, IReadOnlyList<Guid> people);

        /// <summary>
        /// A copy of the ticket: its type, priority, title, description, parent, labels and custom values - not who has
        /// it, its sprint, comments, files or time - starting in its workflow's first status, linked to it ("clones").
        /// </summary>
        Task<(ProjectTicket? Ticket, TicketProblem? Problem)> CopyAsync(Project project, Guid ticketId, User actor);

        /// <summary>
        /// Moves a ticket to another project (2026-11-06, the parity plan's P3): it takes the next number there and keeps its
        /// old key (ProjectTicketFormerKeys: the old key still opens it, its number is never given again); its sub-tasks move
        /// with it; its sprint, versions, components and an epic parent stay behind (they are the old project's); its labels
        /// go by name, its custom values where the new type has the field, its watchers who may browse the project there;
        /// everything else (comments, files, time, links) stays its own. A sub-task moves with its parent, an epic with
        /// tickets under it does not move.
        /// </summary>
        Task<(ProjectTicket? Ticket, TicketProblem? Problem)> MoveToProjectAsync(Project from, Guid ticketId, Project to, TicketRelocation target, User actor);
    }

    public class TicketBook(
        IProjectTicketRepository ticketRepository,
        IGenericRepository<TicketSetupType> projectTypeRepository,
        IProjectSetup setups,
        IGenericRepository<TicketType> typeRepository,
        IGenericRepository<TicketPriority> priorityRepository,
        IGenericRepository<TicketWorkflow> workflowRepository,
        IGenericRepository<TicketWorkflowTransition> transitionRepository,
        IGenericRepository<ProjectTicketChange> changeRepository,
        IGenericRepository<ProjectSprint> sprintRepository,
        IGenericRepository<TicketSetupField> typeFieldRepository,
        IGenericRepository<TicketField> fieldRepository,
        IGenericRepository<TicketFieldOption> optionRepository,
        IGenericRepository<ProjectTicketFieldValue> valueRepository,
        IGenericRepository<ProjectTicketLabel> ticketLabelRepository,
        IGenericRepository<ProjectLabel> projectLabelRepository,
        IGenericRepository<ProjectTicketFormerKey> formerKeyRepository,
        IGenericRepository<ProjectTicketVersion> ticketVersionRepository,
        IGenericRepository<ProjectTicketComponent> ticketComponentRepository,
        IGenericRepository<ProjectTicketLink> linkRepository,
        IGenericRepository<TicketLinkType> linkTypeRepository,
        IGenericRepository<ProjectTicketFile> ticketFileRepository,
        IGenericRepository<TicketStatus> statusRepository,
        IGenericRepository<TicketResolution> resolutionRepository,
        IAssignmentRepository assignmentRepository,
        App.Application.Features.Assignments.IAssignmentLists assignmentLists,
        IUserRepository userRepository,
        IPermissionResolver permissionResolver,
        IProjectAccess projectAccess,
        ITicketMentions mentions,
        ITicketSearchText searchText,
        ITicketNews news,
        IProcessDataStore dataStore,
        IAppLocks locks,
        IUnitOfWork unitOfWork,
        ITicketMoveRights moveRights,
        App.Application.Features.Notifications.ITicketNotices notices) : ITicketBook
    {
        // The changes noted in this call, told to their people once they are committed (ITicketNotices.ChangedAsync).
        private readonly List<(Guid TicketId, Guid ChangeId, User Actor)> noted = [];

        private static TicketProblem NotFound => new(Text.Of("tickets.notFound"), HttpStatusCode.NotFound);

        public async Task<(ProjectTicket? Ticket, TicketProblem? Problem)> OpenAsync(Project project, NewTicket values, User actor)
        {
            var title = values.Title?.Trim() ?? string.Empty;
            if (TitleProblem(title) is { } titleProblem)
                return (null, titleProblem);
            // A new ticket has no files yet: its description shows no image.
            var (description, descriptionProblem) = RichText.Normalize(values.Description, new HashSet<Guid>());
            if (descriptionProblem is not null)
                return (null, new(descriptionProblem));
            var used = projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(project.Id) && t.Tickettypeid == values.TypeId).FirstOrDefault();
            var type = used is null ? null : await typeRepository.GetByIdAsync(values.TypeId);
            if (used is null || type is null || type.Isdeleted)
                return (null, new(Text.Of("tickets.chooseProjectType")));
            var workflow = await workflowRepository.GetByIdAsync(used.Ticketworkflowid);
            if (workflow is null)
                return (null, new(Text.Of("tickets.typeHasNoWorkflow")));
            if (await PriorityProblemAsync(values.PriorityId) is { } priorityProblem)
                return (null, priorityProblem);
            if (await OwnerProblemAsync(project, values.OwnerId) is { } ownerProblem)
                return (null, ownerProblem);
            if (ParentProblem(project, null, type.Kind, values.ParentId) is { } parentProblem)
                return (null, parentProblem);
            if (await SprintProblemAsync(project, type.Kind, values.SprintId) is { } sprintProblem)
                return (null, sprintProblem);
            var (fieldValues, fieldProblem) = await FieldValuesAsync(project.Id, type.Id, values.Fields ?? new Dictionary<Guid, string?>(), requireAll: true);
            if (fieldProblem is not null)
                return (null, fieldProblem);

            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(ProjectLock(project.Id)); // the numbers and the order are the project's
            var lastNumber = LastNumberOf(project.Id);
            var lastRank = ticketRepository.Where(t => t.Projectid == project.Id).Select(t => t.Backlogrank).Max();
            var ticket = new ProjectTicket
            {
                Id = Guid.NewGuid(),
                Projectid = project.Id,
                Number = lastNumber + 1,
                Tickettypeid = type.Id,
                Ticketpriorityid = values.PriorityId,
                Ticketstatusid = workflow.Initialstatusid,
                Title = title,
                Description = description,
                Parentticketid = values.ParentId,
                Reporteruserid = actor.Id,
                Owneruserid = values.OwnerId,
                Projectsprintid = values.SprintId,
                Backlogrank = BacklogRanks.After(lastRank),
                Createdat = DateTime.UtcNow
            };
            ticket.Searchtext = searchText.Of(ticket.Title, ticket.Description);
            ResolveAfterStatus(ticket);
            await ticketRepository.AddAsync(ticket);
            foreach (var value in fieldValues)
            {
                value.Projectticketid = ticket.Id;
                await valueRepository.AddAsync(value);
            }
            await mentions.DescriptionAsync(ticket.Id, ticket.Description, null); // opened with it: no change row
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            await news.ChangedAsync(project.Id, ticket.Id);
            return (ticket, null);
        }

        public async Task<TicketProblem?> SetAsync(Project project, Guid ticketId, string? field, string? value, User actor)
        {
            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(TicketLock(ticketId));
            var ticket = await ticketRepository.GetByIdAsync(ticketId);
            if (ticket is null || ticket.Isdeleted || ticket.Projectid != project.Id)
                return NotFound;
            var before = Snapshot(ticket);
            var name = field?.Trim().ToLowerInvariant();
            if (name is not null && name.StartsWith(TicketFields.FieldPrefix, StringComparison.Ordinal))
                return Guid.TryParse(name[TicketFields.FieldPrefix.Length..], out var fieldId)
                    ? await SetFieldValueAsync(project, ticket, fieldId, value, actor, transaction)
                    : new TicketProblem(Text.Of("tickets.fieldNotChangeable"));
            // Each setter checks first and changes the ticket only when the value is good.
            var problem = name switch
            {
                TicketFields.Title => SetTitle(ticket, value),
                TicketFields.Description => SetDescription(ticket, value),
                TicketFields.Priority => await SetPriorityAsync(ticket, value),
                TicketFields.Owner => await SetOwnerAsync(project, ticket, value),
                TicketFields.Parent => await SetParentAsync(project, ticket, value),
                TicketFields.DueDate => SetDueDate(ticket, value),
                TicketFields.Sprint => await SetSprintAsync(project, ticket, value),
                TicketFields.Points => await SetPointsAsync(project, ticket, value),
                TicketFields.Type => await SetTypeAsync(project, ticket, value),
                TicketFields.Estimate => SetEstimate(ticket, value),
                TicketFields.Resolution => SetResolution(ticket, value),
                TicketFields.StartDate => SetStartDate(ticket, value),
                TicketFields.Flagged => SetFlagged(ticket, value),
                TicketFields.Remaining => SetRemaining(ticket, value),
                TicketFields.Environment => SetEnvironment(ticket, value),
                _ => new TicketProblem(Text.Of("tickets.fieldNotChangeable"))
            };
            if (problem is not null)
                return problem;
            if (name is TicketFields.Title or TicketFields.Description or TicketFields.Environment)
                ticket.Searchtext = searchText.Of(ticket.Title, ticket.Description, ticket.Environment);
            var change = await RecordAsync(ticket, before, null, actor);
            // The description's mentions follow its text; a new one is dated by this change.
            if (name == TicketFields.Description && change is not null)
                await mentions.DescriptionAsync(ticket.Id, ticket.Description, change.Id);
            return await CommitAsync(transaction, project.Id, ticket.Id);
        }

        public async Task<TicketProblem?> PlanAsync(Project project, Guid ticketId, Guid? sprintId, Guid? aboveId, Guid? belowId, User actor)
        {
            await using var transaction = await dataStore.BeginAsync();
            // The project's lock first, then the ticket's - always in this order.
            await locks.TakeAsync(ProjectLock(project.Id));
            await locks.TakeAsync(TicketLock(ticketId));
            var ticket = await ticketRepository.GetByIdAsync(ticketId);
            if (ticket is null || ticket.Isdeleted || ticket.Projectid != project.Id)
                return NotFound;
            var before = Snapshot(ticket);
            // Without Sprints the backlog only orders: a ticket keeps the sprint it is in, for when Sprints is on again.
            if (ticket.Projectsprintid != sprintId && (sprintId is not null || projectAccess.FeaturesOf(project.Id).Contains(ProjectFeatureKind.Sprints)))
            {
                if (await SprintProblemAsync(project, await KindOfAsync(ticket), sprintId) is { } sprintProblem)
                    return sprintProblem;
                ticket.Projectsprintid = sprintId;
            }
            if ((aboveId is not null || belowId is not null) && await RankBetweenAsync(ticket, aboveId, belowId) is { } placeProblem)
                return placeProblem;
            return await SaveAsync(ticket, before, null, actor, transaction);
        }

        public async Task<TicketProblem?> LeaveSprintAsync(Project project, Guid sprintId, Guid? toSprintId, bool everyTicket, User actor, DateTime at)
        {
            if (toSprintId == sprintId)
                return new(Text.Of("tickets.chooseOtherSprint"));
            // Only standard tickets are ever in a sprint, so the sprint they go to is checked once, for that kind.
            if (await SprintProblemAsync(project, TicketTypeKind.Standard, toSprintId) is { } sprintProblem)
                return sprintProblem;

            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(ProjectLock(project.Id));
            var projectId = project.Id;
            var ids = ticketRepository
                .Where(t => t.Projectid == projectId && t.Projectsprintid == sprintId
                    && (everyTicket || (!t.Isdeleted && t.TicketStatus!.Category != TicketStatusCategory.Done)))
                .Select(t => t.Id).ToList();
            foreach (var id in ids)
            {
                await locks.TakeAsync(TicketLock(id));
                var ticket = await ticketRepository.GetByIdAsync(id);
                if (ticket is null || ticket.Projectsprintid != sprintId)
                    continue; // it has left the sprint meanwhile
                var before = Snapshot(ticket);
                ticket.Projectsprintid = toSprintId;
                await RecordAsync(ticket, before, null, actor, at);
            }
            return await CommitAsync(transaction, project.Id, null);
        }

        public async Task<TicketProblem?> MoveAsync(Project project, Guid ticketId, Guid? transitionId, Guid? aboveId, Guid? belowId, User actor)
        {
            await using var transaction = await dataStore.BeginAsync();
            // The project's lock first, then the ticket's - always in this order.
            await locks.TakeAsync(ProjectLock(project.Id));
            await locks.TakeAsync(TicketLock(ticketId));
            var ticket = await ticketRepository.GetByIdAsync(ticketId);
            if (ticket is null || ticket.Isdeleted || ticket.Projectid != project.Id)
                return NotFound;
            var before = Snapshot(ticket);
            Guid? left = null;
            if (transitionId is Guid wanted)
            {
                var workflowId = projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(ticket.Projectid) && t.Tickettypeid == ticket.Tickettypeid)
                    .Select(t => (Guid?)t.Ticketworkflowid).FirstOrDefault();
                var transition = workflowId is Guid flow
                    ? transitionRepository.Where(t => t.Id == wanted && t.Ticketworkflowid == flow).FirstOrDefault()
                    : null;
                if (transition is null)
                    return new(Text.Of("tickets.moveNotInWorkflow"));
                if (statusRepository.Where(s => s.Id == transition.Tostatusid && s.Ispassive).Select(s => s.Name).FirstOrDefault() is string passive)
                    return new(Text.Of("tickets.moveToPassive", new { status = passive }), HttpStatusCode.Conflict);
                if (!(await moveRights.ForAsync(actor, [transition]))(transition))
                    return new(Text.Of("tickets.moveNotYours"), HttpStatusCode.Forbidden);
                if (transition.Tostatusid != ticket.Ticketstatusid) // already there: someone made the same move meanwhile
                {
                    if (!TicketFlow.From(transition, ticket.Ticketstatusid))
                        return new(Text.Of("tickets.movedMeanwhile"), HttpStatusCode.Conflict);
                    left = ticket.Ticketstatusid;
                    ticket.Ticketstatusid = transition.Tostatusid;
                    ResolveAfterStatus(ticket);
                }
            }
            if ((aboveId is not null || belowId is not null) && await RankBetweenAsync(ticket, aboveId, belowId) is { } placeProblem)
                return placeProblem;
            return await SaveAsync(ticket, before, left, actor, transaction);
        }

        public async Task<TicketProblem?> DeleteAsync(Project project, Guid ticketId, User actor)
        {
            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(TicketLock(ticketId));
            var ticket = await ticketRepository.GetByIdAsync(ticketId);
            if (ticket is null || ticket.Isdeleted || ticket.Projectid != project.Id)
                return NotFound;
            if (await ticketRepository.AnyAsync(t => t.Parentticketid == ticketId && !t.Isdeleted))
                return new(Text.Of("tickets.hasChildren"));
            var before = Snapshot(ticket);
            ticket.Isdeleted = true;
            return await SaveAsync(ticket, before, null, actor, transaction);
        }

        public async Task<TicketProblem?> SetWatchersAsync(Project project, Guid ticketId, IReadOnlyList<Guid> people)
        {
            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(TicketLock(ticketId));
            var ticket = await ticketRepository.GetByIdAsync(ticketId);
            if (ticket is null || ticket.Isdeleted || ticket.Projectid != project.Id)
                return NotFound;
            if (await WatchAsync(ticket, project, people) is { } problem)
                return problem;
            return await CommitAsync(transaction, project.Id, ticket.Id);
        }

        // Writes who watches the ticket: people (user decision 2026-10-30, as in Jira: "the tickets I watch" is then one indexed
        // read) who may browse the project - one who may not, or was removed, drops out of the list.
        private async Task<TicketProblem?> WatchAsync(ProjectTicket ticket, Project project, IEnumerable<Guid> people)
        {
            var ids = people.Distinct().ToList();
            var grants = await permissionResolver.LoadAsync();
            var seeing = ids.Count == 0 ? [] : userRepository.Where(u => ids.Contains(u.Id)).ToList()
                .Where(u => projectAccess.RightsOf(grants, u, project).CanBrowse).Select(u => u.Id).ToList();
            var current = await assignmentRepository.GetListAsync(ticket.Watchassignmentid);
            var asked = seeing.Select(id => new App.Application.Features.Assignments.AssigneeRequest("User", id, null, null)).ToList();
            var (list, problem) = await assignmentLists.ReplaceAsync(current, asked, ["User"], Text.Of("tickets.watchedByPeople"));
            if (problem is not null)
                return new(problem);
            if (list is not null && current is null)
                await assignmentRepository.AddAsync(list);
            ticket.Watchassignmentid = list?.Id;
            return null;
        }

        public async Task<(ProjectTicket? Ticket, TicketProblem? Problem)> CopyAsync(Project project, Guid ticketId, User actor)
        {
            var source = ticketRepository.Where(t => t.Id == ticketId && !t.Isdeleted && t.Projectid == project.Id).FirstOrDefault();
            if (source is null)
                return (null, NotFound);
            var fields = (await fieldRepository.GetAllAsync()).ToDictionary(f => f.Id);
            var copied = valueRepository.Where(v => v.Projectticketid == ticketId).ToList()
                .Where(v => fields.ContainsKey(v.Ticketfieldid) && !fields[v.Ticketfieldid].Isdeleted)
                .ToDictionary(v => v.Ticketfieldid, v => TicketValues.Raw(v, fields[v.Ticketfieldid].Datatype));
            // "Copy of <title>" in the company's language, the title cut so that the whole stays within 255.
            var room = 255 - Text.Of("tickets.copyOf", new { title = "" }).Length;
            var title = source.Title.Length > room ? source.Title[..room] : source.Title;
            var (copy, problem) = await OpenAsync(project, new NewTicket(source.Tickettypeid, Text.Of("tickets.copyOf", new { title }), RichText.KeepImages(source.Description, new HashSet<Guid>()),
                source.Ticketpriorityid, null, source.Parentticketid, null, copied), actor);
            if (problem is not null)
                return (null, problem);
            // Its labels, and the link that says where it comes from (the "clones" type, while the company keeps it).
            foreach (var label in ticketLabelRepository.Where(l => l.Projectticketid == ticketId).ToList())
                await ticketLabelRepository.AddAsync(new ProjectTicketLabel { Projectticketid = copy!.Id, Projectlabelid = label.Projectlabelid, Createdat = DateTime.UtcNow });
            if (linkTypeRepository.Where(l => l.Outwardname == "clones" && !l.Isdeleted).FirstOrDefault() is { } clones)
                await linkRepository.AddAsync(new ProjectTicketLink
                {
                    Id = Guid.NewGuid(), Sourceticketid = copy!.Id, Targetticketid = ticketId, Ticketlinktypeid = clones.Id,
                    Actorid = actor.Id, Createdat = DateTime.UtcNow
                });
            await unitOfWork.SaveChangesAsync();
            await news.ChangedAsync(project.Id, copy!.Id);
            return (copy, null);
        }

        // ---- Saving, with the history row ----------------------------------------------------

        private static Dictionary<string, string?> Snapshot(ProjectTicket ticket) => TicketColumns.Snapshot(ticket);

        // Writes the ticket with its history row and ends the call (its transaction).
        private async Task<TicketProblem?> SaveAsync(ProjectTicket ticket, Dictionary<string, string?> before, Guid? leftStatus,
            User actor, IProcessDataTransaction transaction)
        {
            await RecordAsync(ticket, before, leftStatus, actor);
            return await CommitAsync(transaction, ticket.Projectid, ticket.Id);
        }

        // Notes what changed: the status the ticket left and the earlier value of every other changed column
        // (TicketColumns), as one change of the ticket (its next number), at that moment (now unless given), and returns it.
        // Nothing changed: nothing is noted.
        private async Task<ProjectTicketChange?> RecordAsync(ProjectTicket ticket, Dictionary<string, string?> before, Guid? leftStatus, User actor, DateTime? at = null)
        {
            var items = TicketColumns.Recorded.Where(r => r.Value(ticket) != before[r.Column])
                .Select(r => new ProjectTicketChangeItem { Field = r.Column, Oldvalue = before[r.Column] })
                .ToList();
            if (items.Count == 0 && leftStatus is null)
                return null;
            var ticketId = ticket.Id;
            var number = (changeRepository.Where(c => c.Projectticketid == ticketId).Select(c => (int?)c.Number).Max() ?? 0) + 1;
            var change = new ProjectTicketChange
            {
                Id = Guid.NewGuid(),
                Projectticketid = ticketId,
                Number = number,
                Actorid = actor.Id, // a person's actor has the person's Id
                Createdat = at ?? DateTime.UtcNow,
                Oldstatusid = leftStatus
            };
            foreach (var item in items)
                change.Items.Add(item);
            await changeRepository.AddAsync(change);
            noted.Add((ticketId, change.Id, actor));
            return change;
        }

        // Saves and commits; the open screens of the project are told (TicketNews) once it is in.
        private async Task<TicketProblem?> CommitAsync(IProcessDataTransaction transaction, Guid projectId, Guid? ticketId)
        {
            try
            {
                await unitOfWork.SaveChangesAsync();
            }
            catch (ConcurrentChangeException)
            {
                noted.Clear();
                return new(Text.Of("tickets.changedMeanwhile"), HttpStatusCode.Conflict); // not committed: undone
            }
            await transaction.CommitAsync();
            // Inside a caller's transaction (completing a sprint) nothing is in yet: the caller tells, after its commit; the
            // changes' people find them in their notifications then (they are worked out from the history).
            var told = noted.ToList();
            noted.Clear();
            if (!unitOfWork.InTransaction)
            {
                await news.ChangedAsync(projectId, ticketId);
                foreach (var (changedTicket, changeId, actor) in told)
                    await notices.ChangedAsync(changedTicket, changeId, actor);
            }
            return null;
        }

        // Puts the ticket between its new neighbours; when they have no room left, the project's tickets are numbered again first.
        // Neighbours in the other order (someone reordered them meanwhile) are a conflict, and nothing is renumbered for them.
        private async Task<TicketProblem?> RankBetweenAsync(ProjectTicket ticket, Guid? aboveId, Guid? belowId)
        {
            static TicketProblem Reordered() => new(Text.Of("tickets.reorderedMeanwhile"), HttpStatusCode.Conflict);

            (long? Above, long? Below, bool Found) Neighbours()
            {
                var rows = ticketRepository.Where(t => t.Projectid == ticket.Projectid && !t.Isdeleted && (t.Id == aboveId || t.Id == belowId))
                    .Select(t => new { t.Id, t.Backlogrank }).ToList();
                var above = rows.FirstOrDefault(r => r.Id == aboveId);
                var below = rows.FirstOrDefault(r => r.Id == belowId);
                return (above?.Backlogrank, below?.Backlogrank, (aboveId is null || above is not null) && (belowId is null || below is not null));
            }

            if (aboveId == ticket.Id || belowId == ticket.Id)
                return new(Text.Of("tickets.notNextToItself"));
            var (aboveRank, belowRank, found) = Neighbours();
            if (!found)
                return new(Text.Of("tickets.neighbourGone"), HttpStatusCode.Conflict);
            if (aboveRank > belowRank)
                return Reordered();
            var unranked = (aboveId is not null && aboveRank is null) || (belowId is not null && belowRank is null);
            var rank = unranked ? null : BacklogRanks.Between(aboveRank, belowRank);
            if (rank is null)
            {
                await ticketRepository.RenumberAsync(ticket.Projectid, BacklogRanks.Step);
                (aboveRank, belowRank, _) = Neighbours();
                rank = BacklogRanks.Between(aboveRank, belowRank);
                if (rank is null) // still none: in the other order once numbered (an unranked one was above)
                    return Reordered();
            }
            ticket.Backlogrank = rank;
            return null;
        }

        // ---- The fields' rules ---------------------------------------------------------------

        private static TicketProblem? TitleProblem(string title) =>
            title.Length == 0 ? new(Text.Of("tickets.giveTitle"))
            : title.Length > 255 ? new(Text.Of("tickets.titleTooLong"))
            : null;

        private static TicketProblem? SetTitle(ProjectTicket ticket, string? value)
        {
            var title = value?.Trim() ?? string.Empty;
            if (TitleProblem(title) is { } problem)
                return problem;
            ticket.Title = title;
            return null;
        }

        // The description is rich text (RichText): checked, kept in its one form; it may show the ticket's own pictures.
        private TicketProblem? SetDescription(ProjectTicket ticket, string? value)
        {
            var (stored, problem) = RichText.Normalize(value, TicketImages.Of(ticketFileRepository, ticket.Id));
            if (problem is not null)
                return new(problem);
            ticket.Description = stored;
            return null;
        }

        private async Task<TicketProblem?> SetPriorityAsync(ProjectTicket ticket, string? value)
        {
            if (!TryId(value, out var id))
                return new(Text.Of("tickets.priorityNotFound"));
            if (await PriorityProblemAsync(id) is { } problem)
                return problem;
            ticket.Ticketpriorityid = id;
            return null;
        }

        private async Task<TicketProblem?> SetOwnerAsync(Project project, ProjectTicket ticket, string? value)
        {
            if (!TryId(value, out var id))
                return new(Text.Of("tickets.personNotFound"));
            if (await OwnerProblemAsync(project, id) is { } problem)
                return problem;
            ticket.Owneruserid = id;
            return null;
        }

        private async Task<TicketProblem?> SetParentAsync(Project project, ProjectTicket ticket, string? value)
        {
            if (!TryId(value, out var id))
                return new(Text.Of("tickets.parentNotFound"));
            var type = await typeRepository.GetByIdAsync(ticket.Tickettypeid);
            if (type is null)
                return NotFound;
            if (ParentProblem(project, ticket.Id, type.Kind, id) is { } problem)
                return problem;
            ticket.Parentticketid = id;
            return null;
        }

        private static TicketProblem? SetDueDate(ProjectTicket ticket, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                ticket.Duedate = null;
                return null;
            }
            if (!DateTime.TryParseExact(value.Trim(), TicketColumns.DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                return new(Text.Of("tickets.dueDateDay"));
            ticket.Duedate = day;
            return null;
        }

        private async Task<TicketProblem?> SetSprintAsync(Project project, ProjectTicket ticket, string? value)
        {
            if (!TryId(value, out var id))
                return new(Text.Of("tickets.sprintNotInProject"));
            if (await SprintProblemAsync(project, await KindOfAsync(ticket), id) is { } problem)
                return problem;
            ticket.Projectsprintid = id;
            return null;
        }

        // Story points: a number from 0 up, kept to one decimal (the column's size). Given to what is planned: a
        // standard ticket (a sprint adds up its tickets' points).
        private async Task<TicketProblem?> SetPointsAsync(Project project, ProjectTicket ticket, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                ticket.Storypoints = null;
                return null;
            }
            if (!projectAccess.FeaturesOf(project.Id).Contains(ProjectFeatureKind.Estimation))
                return new(ProjectFeatureRules.Off(ProjectFeatureKind.Estimation));
            if (await KindOfAsync(ticket) != TicketTypeKind.Standard)
                return new(Text.Of("tickets.pointsStandardOnly"));
            if (!decimal.TryParse(value.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var points) || points < 0 || points > 9999.9m)
                return new(Text.Of("tickets.pointsRange"));
            ticket.Storypoints = Math.Round(points, 1);
            return null;
        }

        // Another type of the same kind the project uses; its workflow (in the project) must have the ticket's status.
        private async Task<TicketProblem?> SetTypeAsync(Project project, ProjectTicket ticket, string? value)
        {
            if (!Guid.TryParse(value, out var typeId))
                return new(Text.Of("tickets.chooseType"));
            if (typeId == ticket.Tickettypeid)
                return null;
            var projectId = project.Id;
            var used = projectTypeRepository.Where(t => t.Ticketsetupid == setups.SetupIdOf(projectId) && t.Tickettypeid == typeId).FirstOrDefault();
            var type = used is null ? null : await typeRepository.GetByIdAsync(typeId);
            if (used is null || type is null || type.Isdeleted)
                return new(Text.Of("tickets.chooseProjectType"));
            if (type.Kind != await KindOfAsync(ticket))
                return new(Text.Of("tickets.sameKindType"));
            var flowId = used.Ticketworkflowid;
            var flow = await workflowRepository.GetByIdAsync(flowId);
            if (flow is null || !TicketFlow.StatusesOf(flow, transitionRepository.Where(t => t.Ticketworkflowid == flowId).ToList()).Contains(ticket.Ticketstatusid))
                return new(Text.Of("tickets.typeLacksStatus", new { type = type.Name }));
            ticket.Tickettypeid = typeId;
            return null;
        }

        // A ticket's resolution follows its status (TicketResolutionRule): the first of the company's list when it becomes done.
        private void ResolveAfterStatus(ProjectTicket ticket)
        {
            var statusId = ticket.Ticketstatusid;
            var done = statusRepository.Where(s => s.Id == statusId).Select(s => s.Category).FirstOrDefault() == TicketStatusCategory.Done;
            var first = done && ticket.Ticketresolutionid is null
                ? resolutionRepository.Where(r => !r.Isdeleted).OrderBy(r => r.Sortorder).ThenBy(r => r.Name).Select(r => (Guid?)r.Id).FirstOrDefault()
                : null;
            TicketResolutionRule.Apply(ticket, done, first);
        }

        // Set by hand: one of the company's resolutions, on a ticket that is done (empty is refused there: a done ticket has one).
        private TicketProblem? SetResolution(ProjectTicket ticket, string? value)
        {
            var statusId = ticket.Ticketstatusid;
            if (statusRepository.Where(s => s.Id == statusId).Select(s => s.Category).FirstOrDefault() != TicketStatusCategory.Done)
                return new(TicketResolutionRule.NotDone);
            if (!Guid.TryParse(value, out var id) || !resolutionRepository.Where(r => r.Id == id && !r.Isdeleted).Any())
                return new(Text.Of("tickets.chooseResolution"));
            ticket.Ticketresolutionid = id;
            return null;
        }

        private static TicketProblem? SetStartDate(ProjectTicket ticket, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                ticket.Startdate = null;
                return null;
            }
            if (!DateTime.TryParseExact(value.Trim(), TicketColumns.DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                return new(Text.Of("tickets.startDateDay"));
            ticket.Startdate = day;
            return null;
        }

        private static TicketProblem? SetFlagged(ProjectTicket ticket, string? value)
        {
            if (!bool.TryParse(value?.Trim(), out var flagged))
                return new(Text.Of("tickets.trueOrFalse"));
            ticket.Isflagged = flagged;
            return null;
        }

        // The time still needed, as a person says it; empty: the estimate less the time logged again.
        private static TicketProblem? SetRemaining(ProjectTicket ticket, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                ticket.Remainingminutes = null;
                return null;
            }
            if (value.Trim() == "0")
            {
                ticket.Remainingminutes = 0;
                return null;
            }
            if (!TicketValues.TryMinutes(value, out var minutes))
                return new(Text.Of("tickets.remainingDuration"));
            ticket.Remainingminutes = minutes;
            return null;
        }

        // Where it happens: rich text like the description (it may show the ticket's pictures).
        private TicketProblem? SetEnvironment(ProjectTicket ticket, string? value)
        {
            var (stored, problem) = RichText.Normalize(value, TicketImages.Of(ticketFileRepository, ticket.Id));
            if (problem is not null)
                return new(problem);
            ticket.Environment = stored;
            return null;
        }

        // The estimate: a duration ("1h 30m"); empty clears it.
        private static TicketProblem? SetEstimate(ProjectTicket ticket, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                ticket.Estimateminutes = null;
                return null;
            }
            if (!TicketValues.TryMinutes(value, out var minutes))
                return new(Text.Of("tickets.estimateDuration"));
            ticket.Estimateminutes = minutes;
            return null;
        }

        // A custom field of the ticket's type in its project: its value is read for the field's type and kept in its own
        // row (none: no value); the history keeps what it replaced, under the field's Id.
        private async Task<TicketProblem?> SetFieldValueAsync(Project project, ProjectTicket ticket, Guid fieldId, string? value, User actor, IProcessDataTransaction transaction)
        {
            var (values, problem) = await FieldValuesAsync(project.Id, ticket.Tickettypeid, new Dictionary<Guid, string?> { [fieldId] = value }, requireAll: false);
            if (problem is not null)
                return problem;
            var ticketId = ticket.Id;
            var field = (await fieldRepository.GetByIdAsync(fieldId))!;
            var old = valueRepository.Where(v => v.Projectticketid == ticketId && v.Ticketfieldid == fieldId).FirstOrDefault();
            var before = TicketValues.Raw(old, field.Datatype);
            var after = values.FirstOrDefault();
            if (before == TicketValues.Raw(after, field.Datatype))
                return null;
            if (old is not null && after is not null)
            {
                after.Projectticketid = ticketId;
                after.Updatedat = DateTime.UtcNow;
                valueRepository.Update(after);
            }
            else if (old is not null)
                valueRepository.Delete(old);
            else if (after is not null)
            {
                after.Projectticketid = ticketId;
                await valueRepository.AddAsync(after);
            }
            var number = (changeRepository.Where(c => c.Projectticketid == ticketId).Select(c => (int?)c.Number).Max() ?? 0) + 1;
            var change = new ProjectTicketChange { Id = Guid.NewGuid(), Projectticketid = ticketId, Number = number, Actorid = actor.Id, Createdat = DateTime.UtcNow };
            change.Items.Add(new ProjectTicketChangeItem { Field = fieldId.ToString(), Oldvalue = before });
            await changeRepository.AddAsync(change);
            noted.Add((ticketId, change.Id, actor));
            return await CommitAsync(transaction, project.Id, ticketId);
        }

        // The custom values asked for a type in a project: each field must be on the type there and not removed; with
        // requireAll (a new ticket) every required one must have a value. The rows come back without their ticket.
        private async Task<(List<ProjectTicketFieldValue> Values, TicketProblem? Problem)> FieldValuesAsync(Guid projectId, Guid typeId,
            IReadOnlyDictionary<Guid, string?> asked, bool requireAll)
        {
            var onType = typeFieldRepository.Where(f => f.Ticketsetupid == setups.SetupIdOf(projectId) && f.Tickettypeid == typeId).ToList();
            var ids = onType.Select(f => f.Ticketfieldid).ToList();
            var fields = fieldRepository.Where(f => ids.Contains(f.Id) && !f.Isdeleted).ToList().ToDictionary(f => f.Id);
            var values = new List<ProjectTicketFieldValue>();
            foreach (var (fieldId, text) in asked)
            {
                if (!fields.TryGetValue(fieldId, out var field))
                    return (values, new(Text.Of("tickets.fieldNotOnType")));
                var options = optionRepository.Where(o => o.Ticketfieldid == fieldId && !o.Isdeleted).Select(o => o.Id).ToList();
                var (value, problem) = TicketValues.Read(field, text, options, id => userRepository.Where(u => u.Id == id && !u.Isdeleted).Any());
                if (problem is not null)
                    return (values, new(problem));
                if (value is null && onType.Any(f => f.Ticketfieldid == fieldId && f.Isrequired))
                    return (values, new(Text.Of("tickets.fieldRequired", new { field = field.Name })));
                if (value is not null)
                    values.Add(value);
            }
            if (requireAll)
                foreach (var required in onType.Where(f => f.Isrequired && fields.ContainsKey(f.Ticketfieldid)))
                    if (values.All(v => v.Ticketfieldid != required.Ticketfieldid))
                        return (values, new(Text.Of("tickets.fieldRequired", new { field = fields[required.Ticketfieldid].Name })));
            await Task.CompletedTask;
            return (values, null);
        }

        private async Task<TicketTypeKind?> KindOfAsync(ProjectTicket ticket) =>
            (await typeRepository.GetByIdAsync(ticket.Tickettypeid))?.Kind;

        // A sprint holds standard tickets of its own project, and takes no more once it is closed. A sub-task is in
        // its parent's sprint, an epic in none.
        private async Task<TicketProblem?> SprintProblemAsync(Project project, TicketTypeKind? kind, Guid? sprintId)
        {
            if (sprintId is not Guid id)
                return null;
            if (!projectAccess.FeaturesOf(project.Id).Contains(ProjectFeatureKind.Sprints))
                return new(ProjectFeatureRules.Off(ProjectFeatureKind.Sprints));
            if (kind != TicketTypeKind.Standard)
                return new(kind == TicketTypeKind.SubTask
                    ? Text.Of("tickets.subTaskSprint")
                    : Text.Of("tickets.epicNoSprint"));
            var sprint = await sprintRepository.GetByIdAsync(id);
            if (sprint is null || sprint.Projectid != project.Id)
                return new(Text.Of("tickets.sprintNotInProject"));
            return SprintRules.StateOf(sprint) == SprintState.Closed ? new(Text.Of("tickets.closedSprintFull")) : null;
        }

        // An empty value clears the field (id null); anything else must be an Id.
        private static bool TryId(string? value, out Guid? id)
        {
            id = null;
            if (string.IsNullOrWhiteSpace(value))
                return true;
            if (!Guid.TryParse(value, out var parsed))
                return false;
            id = parsed;
            return true;
        }

        private async Task<TicketProblem?> PriorityProblemAsync(Guid? id) =>
            id is Guid priority && await priorityRepository.GetByIdAsync(priority) is not { Isdeleted: false }
                ? new(Text.Of("tickets.priorityNotFound"))
                : null;

        // A ticket is given to someone who may work in its project.
        private async Task<TicketProblem?> OwnerProblemAsync(Project project, Guid? id)
        {
            if (id is not Guid ownerId)
                return null;
            var owner = await userRepository.GetByIdAsync(ownerId);
            if (owner is null || owner.Isdeleted)
                return new(Text.Of("tickets.personNotFound"));
            var grants = await permissionResolver.LoadAsync();
            return projectAccess.RightsOf(grants, owner, project).May(TicketPermissions.Assignable)
                ? null
                : new(Text.Of("tickets.cannotWorkHere", new { name = PersonName.Of(owner) }));
        }

        // The parent rule, by the type's kind: a sub-task is under a standard ticket (and always has one), a standard
        // ticket may be under an epic, an epic has no parent. The parent is a ticket of the same project.
        private TicketProblem? ParentProblem(Project project, Guid? ticketId, TicketTypeKind kind, Guid? parentId)
        {
            if (parentId is not Guid id)
                return kind == TicketTypeKind.SubTask ? new(Text.Of("tickets.subTaskNeedsParent")) : null;
            if (kind == TicketTypeKind.Epic)
                return new(Text.Of("tickets.epicNoParent"));
            if (id == ticketId)
                return new(Text.Of("tickets.ownParent"));
            var parent = ticketRepository.Where(t => t.Id == id && !t.Isdeleted)
                .Select(t => new { t.Projectid, t.TicketType!.Kind }).FirstOrDefault();
            if (parent is null || parent.Projectid != project.Id)
                return new(Text.Of("tickets.parentNotFound"));
            return kind == TicketTypeKind.SubTask
                ? parent.Kind == TicketTypeKind.Standard ? null : new(Text.Of("tickets.subTaskParentStandard"))
                : parent.Kind == TicketTypeKind.Epic ? null : new(Text.Of("tickets.parentIsEpic"));
        }

        // A project's highest number given: its tickets' and the keys tickets had there before they moved (never given again).
        private int LastNumberOf(Guid projectId) => Math.Max(
            ticketRepository.Where(t => t.Projectid == projectId).Select(t => (int?)t.Number).Max() ?? 0,
            formerKeyRepository.Where(k => k.Projectid == projectId).Select(k => (int?)k.Number).Max() ?? 0);

        public async Task<(ProjectTicket? Ticket, TicketProblem? Problem)> MoveToProjectAsync(Project from, Guid ticketId, Project to, TicketRelocation target, User actor)
        {
            if (from.Id == to.Id)
                return (null, new(Text.Of("tickets.chooseOtherProject")));
            await using var transaction = await dataStore.BeginAsync();
            // Both projects' locks (always in the same order), then the ticket's.
            foreach (var projectId in new[] { from.Id, to.Id }.Order())
                await locks.TakeAsync(ProjectLock(projectId));
            await locks.TakeAsync(TicketLock(ticketId));
            var ticket = await ticketRepository.GetByIdAsync(ticketId);
            if (ticket is null || ticket.Isdeleted || ticket.Projectid != from.Id)
                return (null, NotFound);
            var kind = await KindOfAsync(ticket);
            var childIds = ticketRepository.Where(t => t.Parentticketid == ticketId && !t.Isdeleted).Select(t => t.Id).ToList();
            if (kind == TicketTypeKind.SubTask)
                return (null, new(Text.Of("tickets.subTaskMovesWithParent")));
            if (kind == TicketTypeKind.Epic && childIds.Count > 0)
                return (null, new(Text.Of("tickets.epicHasTickets")));

            // Where it goes: the type asked, of its kind, used there; the status asked, in that type's workflow there.
            var targetSetup = setups.SetupIdOf(to.Id);
            var used = projectTypeRepository.Where(t => t.Ticketsetupid == targetSetup).ToList();
            List<Guid> StatusesThere(Guid typeId)
            {
                var flowId = used.FirstOrDefault(u => u.Tickettypeid == typeId)?.Ticketworkflowid;
                var flow = flowId is Guid id ? workflowRepository.Where(w => w.Id == id).FirstOrDefault() : null;
                return flow is null ? [] : TicketFlow.StatusesOf(flow, transitionRepository.Where(t => t.Ticketworkflowid == flow.Id).ToList());
            }
            Guid InitialThere(Guid typeId)
            {
                var flowId = used.First(u => u.Tickettypeid == typeId).Ticketworkflowid;
                return workflowRepository.Where(w => w.Id == flowId).Select(w => w.Initialstatusid).First();
            }
            var type = used.Any(u => u.Tickettypeid == target.TypeId) ? await typeRepository.GetByIdAsync(target.TypeId) : null;
            if (type is null || type.Isdeleted || type.Kind != kind)
                return (null, new(Text.Of("tickets.chooseSameKindType")));
            if (!StatusesThere(type.Id).Contains(target.StatusId))
                return (null, new(Text.Of("tickets.chooseOtherStatus")));
            // Its sub-tasks: their own type if it is used there, else the first sub-task type there; their status if it is there, else the first.
            var subTypes = used.Select(u => u.Tickettypeid).ToList();
            var subTaskTypeThere = typeRepository.Where(t => subTypes.Contains(t.Id) && !t.Isdeleted && t.Kind == TicketTypeKind.SubTask)
                .OrderBy(t => t.Sortorder).ThenBy(t => t.Name).Select(t => (Guid?)t.Id).FirstOrDefault();
            if (childIds.Count > 0 && subTaskTypeThere is null)
                return (null, new(Text.Of("tickets.noSubTaskType")));

            var lastNumber = LastNumberOf(to.Id);
            var lastRank = ticketRepository.Where(t => t.Projectid == to.Id).Select(t => t.Backlogrank).Max();
            var labelsThere = projectLabelRepository.Where(l => l.Projectid == to.Id && !l.Isdeleted).ToList();
            async Task<TicketProblem?> RelocateAsync(ProjectTicket moving, Guid typeId, Guid statusId, bool keepParent)
            {
                var before = Snapshot(moving);
                Guid? left = moving.Ticketstatusid != statusId ? moving.Ticketstatusid : null;
                await formerKeyRepository.AddAsync(new ProjectTicketFormerKey { Projectid = from.Id, Number = moving.Number, Projectticketid = moving.Id, Createdat = DateTime.UtcNow });
                moving.Projectid = to.Id;
                moving.Number = ++lastNumber;
                moving.Tickettypeid = typeId;
                moving.Ticketstatusid = statusId;
                if (!keepParent)
                    moving.Parentticketid = null;
                moving.Projectsprintid = null;
                moving.Backlogrank = BacklogRanks.After(lastRank);
                lastRank = moving.Backlogrank;
                ResolveAfterStatus(moving);
                var movingId = moving.Id;
                // Custom values stay where the type there has the field.
                var fieldsThere = typeFieldRepository.Where(f => f.Ticketsetupid == targetSetup && f.Tickettypeid == typeId).Select(f => f.Ticketfieldid).ToHashSet();
                foreach (var value in valueRepository.Where(v => v.Projectticketid == movingId).ToList().Where(v => !fieldsThere.Contains(v.Ticketfieldid)))
                    valueRepository.Delete(value);
                // Labels go by name (a name the project there has not used becomes one of its labels).
                var worn = ticketLabelRepository.Where(l => l.Projectticketid == movingId).ToList();
                var wornIds = worn.Select(w => w.Projectlabelid).ToList();
                var names = wornIds.Count == 0 ? [] : projectLabelRepository.Where(l => wornIds.Contains(l.Id)).Select(l => l.Name).ToList();
                foreach (var old in worn)
                    ticketLabelRepository.Delete(old);
                foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    var label = labelsThere.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
                    if (label is null)
                    {
                        label = new ProjectLabel { Id = Guid.NewGuid(), Projectid = to.Id, Name = name };
                        labelsThere.Add(label);
                        await projectLabelRepository.AddAsync(label);
                    }
                    await ticketLabelRepository.AddAsync(new ProjectTicketLabel { Projectticketid = movingId, Projectlabelid = label.Id, Createdat = DateTime.UtcNow });
                }
                // Versions and components are the old project's.
                foreach (var version in ticketVersionRepository.Where(v => v.Projectticketid == movingId).ToList())
                    ticketVersionRepository.Delete(version);
                foreach (var component in ticketComponentRepository.Where(c => c.Projectticketid == movingId).ToList())
                    ticketComponentRepository.Delete(component);
                await RecordAsync(moving, before, left, actor);
                // Its watchers who may not browse the project there drop out (a watcher is someone who can see it).
                var watching = await assignmentRepository.GetListAsync(moving.Watchassignmentid);
                return watching is null ? null
                    : await WatchAsync(moving, to, watching.Assignees.Where(a => a.Userid != null && !a.Isexcluded).Select(a => a.Userid!.Value).ToList());
            }

            if (await RelocateAsync(ticket, type.Id, target.StatusId, keepParent: false) is { } watchProblem)
                return (null, watchProblem);
            foreach (var childId in childIds)
            {
                await locks.TakeAsync(TicketLock(childId));
                var child = await ticketRepository.GetByIdAsync(childId);
                if (child is null)
                    continue;
                var childType = used.Any(u => u.Tickettypeid == child.Tickettypeid) && (await typeRepository.GetByIdAsync(child.Tickettypeid))?.Kind == TicketTypeKind.SubTask
                    ? child.Tickettypeid : subTaskTypeThere!.Value;
                var childStatus = StatusesThere(childType).Contains(child.Ticketstatusid) ? child.Ticketstatusid : InitialThere(childType);
                if (await RelocateAsync(child, childType, childStatus, keepParent: true) is { } childProblem)
                    return (null, childProblem);
            }
            if (await CommitAsync(transaction, to.Id, ticketId) is { } problem)
                return (null, problem);
            if (!unitOfWork.InTransaction)
                await news.ChangedAsync(from.Id, ticketId);
            return (ticket, null);
        }

        /// <summary>The lock of a project: its numbers, order, flows and board (TicketBook, TicketWorkflowBook, project settings).</summary>
        public static string ProjectLock(Guid projectId) => $"project:{projectId:N}";
        /// <summary>The lock of the project codes: a code is checked free and taken under it (a new project, a code change).</summary>
        public const string CodesLock = "project:codes";
        private static string TicketLock(Guid ticketId) => $"ticket:{ticketId:N}";
    }
}
