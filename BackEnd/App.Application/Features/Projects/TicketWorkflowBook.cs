using App.Application.Contracts.Persistence;
using App.Application.Features.Assignments;
using App.Application.Features.Processes;
using App.Application.Texts;
using App.Domain.Entities;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// One move of a workflow as a screen sends it: from a status (null: from any status) to one, what its button says, and
    /// who may take it (2026-12-10: people, positions, departments, denied ones; empty - whoever may move tickets; null -
    /// a kept move keeps its list, a new one has none).
    /// </summary>
    public record WorkflowMoveRequest(Guid? FromStatusId, Guid ToStatusId, string? Name, List<AssigneeRequest>? Who = null);

    /// <summary>Where a status's box sits in the workflow's drawing (2026-12-10: placed by hand).</summary>
    public record WorkflowPlaceRequest(Guid StatusId, int X, int Y);

    /// <summary>
    /// A whole workflow as a screen sends it: its name, the status a new ticket starts in, every move, and where the boxes
    /// sit (null: as they are; a status not named keeps its place).
    /// </summary>
    public record SaveWorkflowRequest(string? Name, Guid? InitialStatusId, List<WorkflowMoveRequest>? Moves, List<WorkflowPlaceRequest>? Places = null);

    /// <summary>
    /// The one place that writes ticket workflows (user decision 2026-10-30): a template (Administration) or a project's
    /// own workflow. A new project starts from a copy of a template (its moves' who-lists copied too); a project changes
    /// only its copy. A workflow's statuses are its initial status and its moves' ends (TicketFlow); where their boxes sit in
    /// the drawing is kept for the ones placed by hand (TicketWorkflowPlaces; a status leaving takes its place with it, a
    /// copy gets the template's). A move's who-list is
    /// written by AssignmentLists and goes with the move (ITicketMoveRights reads it). The rules: a move has two different statuses
    /// and a name; the same two statuses once, the same name once from the same status; a status reached "from any
    /// status" is not also reached from one status; a status leaves a project's workflow only when none of the
    /// project's tickets is in it (blocked, with the count - no mapping). A status that leaves all of a project's
    /// workflows leaves its board too.
    /// </summary>
    public interface ITicketWorkflowBook
    {
        /// <summary>The project's own copy of a template, with its moves (added, not saved).</summary>
        Task<TicketWorkflow> CopyAsync(TicketWorkflow template, Guid projectId);

        /// <summary>
        /// A new workflow - a template (projectId null) or a project's own - starting in the first "to do" status with no moves
        /// (its editor builds it); its name unique among its owner's. Added, not saved; why not, or null.
        /// </summary>
        Task<(TicketWorkflow? Workflow, string? Problem)> NewAsync(string? name, Guid? projectId);

        /// <summary>Saves the workflow (tracked: GetByIdAsync) as asked, in one transaction; why not, or null.</summary>
        Task<string?> SaveAsync(TicketWorkflow workflow, SaveWorkflowRequest request);
    }

    public class TicketWorkflowBook(
        IGenericRepository<TicketWorkflow> workflowRepository,
        IGenericRepository<TicketWorkflowTransition> transitionRepository,
        IGenericRepository<TicketWorkflowPlace> placeRepository,
        IGenericRepository<TicketStatus> statusRepository,
        IGenericRepository<TicketSetupType> projectTypeRepository,
        IProjectSetup setups,
        IGenericRepository<ProjectBoardColumnStatus> columnStatusRepository,
        IGenericRepository<ProjectTicket> ticketRepository,
        IProcessDataStore dataStore,
        IAppLocks locks,
        IAssignmentRepository assignmentRepository,
        IAssignmentLists assignmentLists,
        IUnitOfWork unitOfWork) : ITicketWorkflowBook
    {
        public async Task<(TicketWorkflow? Workflow, string? Problem)> NewAsync(string? name, Guid? projectId)
        {
            var named = name?.Trim() ?? string.Empty;
            if (named.Length == 0 || named.Length > 200)
                return (null, projectId is null ? Text.Of("workTracking.nameTemplate") : Text.Of("workTracking.nameWorkflow"));
            if (await workflowRepository.AnyAsync(w => w.Projectid == projectId && w.Name == named && !w.Isdeleted))
                return (null, projectId is null ? Text.Of("workTracking.templateNameTaken") : Text.Of("workTracking.projectWorkflowNameTaken"));
            var first = (await statusRepository.GetAllAsync()).Where(s => !s.Isdeleted && !s.Ispassive)
                .OrderBy(s => s.Category).ThenBy(s => s.Name).FirstOrDefault();
            if (first is null)
                return (null, Text.Of("workTracking.makeStatusFirst"));
            var workflow = new TicketWorkflow { Id = Guid.NewGuid(), Name = named, Initialstatusid = first.Id, Projectid = projectId };
            await workflowRepository.AddAsync(workflow);
            return (workflow, null);
        }

        public async Task<TicketWorkflow> CopyAsync(TicketWorkflow template, Guid projectId)
        {
            var templateId = template.Id;
            var copy = new TicketWorkflow
            {
                Id = Guid.NewGuid(),
                Name = template.Name,
                Initialstatusid = template.Initialstatusid,
                Projectid = projectId
            };
            foreach (var move in transitionRepository.Where(t => t.Ticketworkflowid == templateId).ToList())
                copy.Transitions.Add(new TicketWorkflowTransition
                {
                    Id = Guid.NewGuid(),
                    Ticketworkflowid = copy.Id,
                    Name = move.Name,
                    Fromstatusid = move.Fromstatusid,
                    Tostatusid = move.Tostatusid,
                    Assignment = await assignmentRepository.GetListAsync(move.Assignmentid) is { } list ? AssignmentLists.CopyOf(list) : null
                });
            foreach (var place in placeRepository.Where(p => p.Ticketworkflowid == templateId).ToList())
                copy.Places.Add(new TicketWorkflowPlace
                {
                    Id = Guid.NewGuid(), Ticketworkflowid = copy.Id, Ticketstatusid = place.Ticketstatusid, X = place.X, Y = place.Y
                });
            await workflowRepository.AddAsync(copy);
            return copy;
        }

        // How far from the drawing's start a box may be put (its units); farther is brought back to the edge.
        private const int PlaceLimit = 100_000;

        public async Task<string?> SaveAsync(TicketWorkflow workflow, SaveWorkflowRequest request)
        {
            var name = request.Name?.Trim() ?? string.Empty;
            if (name.Length == 0)
                return Text.Of("workTracking.nameWorkflow");
            if (name.Length > 200)
                return Text.Of("workTracking.workflowNameTooLong");
            var (workflowId, owner) = (workflow.Id, workflow.Projectid);
            if (await workflowRepository.AnyAsync(w => w.Id != workflowId && w.Projectid == owner && w.Name == name && !w.Isdeleted))
                return owner is null ? Text.Of("workTracking.workflowNameTaken") : Text.Of("workTracking.projectWorkflowNameTaken");
            var statuses = (await statusRepository.GetAllAsync()).ToDictionary(s => s.Id);
            string StatusName(Guid? id) => id is Guid s && statuses.TryGetValue(s, out var status) ? status.Name : Text.Of("workTracking.anyStatus");

            var current = transitionRepository.Where(t => t.Ticketworkflowid == workflowId).ToList();
            var before = TicketFlow.StatusesOf(workflow, current).ToHashSet();
            // A status deleted in Administration, or passive (2026-12-10), may stay where it already is, but is not newly chosen.
            string? Unusable(Guid id) =>
                !statuses.TryGetValue(id, out var status) ? Text.Of("workTracking.chosenStatusNotFound")
                : status.Isdeleted && !before.Contains(id) ? Text.Of("workTracking.statusDeleted", new { name = status.Name })
                : status.Ispassive && !before.Contains(id) ? Text.Of("workTracking.statusPassive", new { name = status.Name }) : null;

            if (request.InitialStatusId is not Guid initial)
                return Text.Of("workTracking.chooseInitialStatus");
            if (Unusable(initial) is { } initialProblem)
                return initialProblem;
            // New tickets start there: never a passive one.
            if (statuses[initial].Ispassive)
                return Text.Of("workTracking.passiveCannotStart", new { name = statuses[initial].Name });

            var moves = new List<(Guid? From, Guid To, string Name, List<AssigneeRequest>? Who)>();
            foreach (var move in request.Moves ?? [])
            {
                var statusProblem = (move.FromStatusId is Guid from ? Unusable(from) : null) ?? Unusable(move.ToStatusId);
                if (statusProblem is not null)
                    return statusProblem;
                if (move.FromStatusId == move.ToStatusId)
                    return Text.Of("workTracking.moveToSameStatus", new { source = StatusName(move.FromStatusId) });
                var moveName = string.IsNullOrWhiteSpace(move.Name) ? StatusName(move.ToStatusId) : move.Name.Trim();
                if (moveName.Length > 100)
                    return Text.Of("workTracking.moveButtonTooLong");
                if (moves.Any(m => m.From == move.FromStatusId && m.To == move.ToStatusId))
                    return Text.Of("workTracking.twoMoves", new { source = StatusName(move.FromStatusId), to = StatusName(move.ToStatusId) });
                if (moves.Any(m => m.From == move.FromStatusId && string.Equals(m.Name, moveName, StringComparison.OrdinalIgnoreCase)))
                    return Text.Of("workTracking.twoMovesSameName", new { source = StatusName(move.FromStatusId), name = moveName });
                moves.Add((move.FromStatusId, move.ToStatusId, moveName, move.Who));
            }
            foreach (var target in moves.GroupBy(m => m.To).Where(g => g.Any(m => m.From is null) && g.Any(m => m.From is not null)))
                return Text.Of("workTracking.reachedTwice", new { status = StatusName(target.Key), source = StatusName(target.First(m => m.From is not null).From) });

            var after = new[] { initial }.Concat(moves.SelectMany(m => m.From is Guid f ? new[] { f, m.To } : [m.To])).ToHashSet();
            var leaving = before.Where(s => !after.Contains(s)).ToList();

            await using var transaction = await dataStore.BeginAsync();
            // The projects whose setups use the workflow (its own project's, or - a company workflow - every project sharing a
            // setup with it): no ticket of theirs may be left in a status it leaves.
            var uses = projectTypeRepository.Where(t => t.Ticketworkflowid == workflowId).Select(t => new { t.Ticketsetupid, t.Tickettypeid }).ToList();
            var affected = uses.Select(u => u.Ticketsetupid).Distinct().SelectMany(setupId => setups.ProjectsOf(setupId).Select(p => (Project: p, Setup: setupId))).ToList();
            foreach (var (projectId, setupId) in affected.OrderBy(a => a.Project))
            {
                await locks.TakeAsync(TicketBook.ProjectLock(projectId)); // no ticket moves into a status while it leaves
                var types = uses.Where(u => u.Ticketsetupid == setupId).Select(u => u.Tickettypeid).ToList();
                var stuck = ticketRepository
                    .Where(t => t.Projectid == projectId && !t.Isdeleted && types.Contains(t.Tickettypeid) && leaving.Contains(t.Ticketstatusid))
                    .GroupBy(t => t.Ticketstatusid)
                    .Select(g => new { Status = g.Key, Count = g.Count() })
                    .FirstOrDefault();
                if (stuck is not null)
                    return workflow.Projectid is null
                        ? stuck.Count == 1
                            ? Text.Of("workTracking.stuckSharedOne", new { status = StatusName(stuck.Status), count = stuck.Count })
                            : Text.Of("workTracking.stuckSharedMany", new { status = StatusName(stuck.Status), count = stuck.Count })
                        : stuck.Count == 1
                            ? Text.Of("workTracking.stuckOne", new { status = StatusName(stuck.Status), count = stuck.Count })
                            : Text.Of("workTracking.stuckMany", new { status = StatusName(stuck.Status), count = stuck.Count });
            }

            workflow.Name = name;
            workflow.Initialstatusid = initial;
            foreach (var old in current.Where(t => !moves.Any(m => m.From == t.Fromstatusid && m.To == t.Tostatusid)))
            {
                transitionRepository.Delete(old);
                if (await assignmentRepository.GetListAsync(old.Assignmentid) is { } gone)
                    assignmentRepository.Delete(gone); // a list goes with its holder
            }
            foreach (var (from, to, moveName, who) in moves)
            {
                var kept = current.FirstOrDefault(t => t.Fromstatusid == from && t.Tostatusid == to);
                // Who may take it: as asked; not asked, a kept move keeps its list.
                var listId = kept?.Assignmentid;
                if (who is not null)
                {
                    var heldList = await assignmentRepository.GetListAsync(kept?.Assignmentid);
                    var (list, listProblem) = await assignmentLists.ReplaceAsync(heldList, who, AssigneeTypes.People, Text.Of("workTracking.moveWhoUnknown"));
                    if (listProblem is not null)
                        return listProblem;
                    if (list is not null && heldList is null)
                    {
                        list.Id = Guid.NewGuid();
                        await assignmentRepository.AddAsync(list);
                    }
                    listId = list?.Id;
                }
                if (kept is not null)
                {
                    if (kept.Name != moveName || kept.Assignmentid != listId)
                    {
                        kept.Name = moveName;
                        kept.Assignmentid = listId;
                        transitionRepository.Update(kept);
                    }
                }
                else
                    await transitionRepository.AddAsync(new TicketWorkflowTransition
                    {
                        Id = Guid.NewGuid(),
                        Ticketworkflowid = workflowId,
                        Name = moveName,
                        Fromstatusid = from,
                        Tostatusid = to,
                        Assignmentid = listId
                    });
            }

            // Where the boxes sit: as asked, for the statuses it has; a status that leaves takes its place with it.
            var places = placeRepository.Where(p => p.Ticketworkflowid == workflowId).ToList();
            foreach (var gone in places.Where(p => !after.Contains(p.Ticketstatusid)))
                placeRepository.Delete(gone);
            foreach (var wanted in (request.Places ?? []).Where(p => after.Contains(p.StatusId)).GroupBy(p => p.StatusId).Select(g => g.Last()))
            {
                var (x, y) = (Math.Clamp(wanted.X, -PlaceLimit, PlaceLimit), Math.Clamp(wanted.Y, -PlaceLimit, PlaceLimit));
                if (places.FirstOrDefault(p => p.Ticketstatusid == wanted.StatusId) is { } kept)
                {
                    if (kept.X != x || kept.Y != y)
                    {
                        (kept.X, kept.Y) = (x, y);
                        placeRepository.Update(kept);
                    }
                }
                else
                    await placeRepository.AddAsync(new TicketWorkflowPlace
                    {
                        Id = Guid.NewGuid(), Ticketworkflowid = workflowId, Ticketstatusid = wanted.StatusId, X = x, Y = y
                    });
            }

            // A status no workflow of a project has any more leaves its board (it would be a column's dead entry).
            foreach (var (ownerId, setupId) in affected.Where(_ => leaving.Count > 0))
            {
                var others = projectTypeRepository.Where(t => t.Ticketsetupid == setupId && t.Ticketworkflowid != workflowId)
                    .Select(t => t.Ticketworkflowid).Distinct().ToList();
                var stillUsed = new HashSet<Guid>();
                foreach (var other in workflowRepository.Where(w => others.Contains(w.Id)).ToList())
                {
                    var otherId = other.Id;
                    stillUsed.UnionWith(TicketFlow.StatusesOf(other, transitionRepository.Where(t => t.Ticketworkflowid == otherId).ToList()));
                }
                foreach (var row in columnStatusRepository.Where(m => m.Projectid == ownerId && leaving.Contains(m.Ticketstatusid)).ToList())
                    if (!stillUsed.Contains(row.Ticketstatusid))
                        columnStatusRepository.Delete(row);
            }

            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return null;
        }
    }
}
