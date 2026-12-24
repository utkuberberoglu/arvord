using App.Application.Contracts.Persistence;
using App.Application.Texts;
using App.Domain.Entities;

namespace App.Application.Features.Assignments
{
    /// <summary>One target of a list: Type and the Id it needs (see FlowAssigneeDto); Excluded: its people are left out.</summary>
    public record AssigneeRequest(string? Type, Guid? UserId, Guid? PositionId, Guid? DepartmentId, bool Excluded = false);

    /// <summary>
    /// Which targets a list takes (the backend says it; the picker shows the same). Wherever a department can be chosen,
    /// so can a department with its sub-departments (DepartmentTree; user decision 2026-10-30: "only if wanted").
    /// </summary>
    public static class AssigneeTypes
    {
        /// <summary>Who does a step, who watches it.</summary>
        public static readonly string[] Step = ["User", "Position", "Department", "DepartmentTree", "DepartmentManager", "InitiatorManager", "Initiator"];
        /// <summary>Who may start a process (nobody has started it yet: no requester-based targets).</summary>
        public static readonly string[] Start = ["Everyone", "User", "Position", "Department", "DepartmentTree", "DepartmentManager"];
        /// <summary>Delegates and permission lists: people, positions, departments (user decision 2026-10-07).</summary>
        public static readonly string[] People = ["User", "Position", "Department", "DepartmentTree"];
    }

    /// <summary>
    /// Writing a list (user decision 2026-10-07): the one place that checks the targets asked for and makes a holder's
    /// assignment look like them - a step's assignees and watchers, a delegation's delegates, a running step's
    /// delegates. Nothing is saved here; the caller saves with its own change.
    /// </summary>
    public interface IAssignmentLists
    {
        /// <summary>
        /// The list to hold, made like the requested targets: null when they are none (the current list is deleted with
        /// its rows); kept rows stay (only "left out" may change), missing ones go, new ones are added. The current list
        /// must be tracked with its rows. Problem: a target of a type not in types (unknown), a record not found, one
        /// chosen twice.
        /// </summary>
        Task<(Assignment? List, string? Problem)> ReplaceAsync(Assignment? current, IReadOnlyList<AssigneeRequest>? requested, string[] types, string unknown);
    }

    public class AssignmentLists(
        IUserRepository userRepository,
        IPositionRepository positionRepository,
        IDepartmentRepository departmentRepository,
        IAssignmentRepository assignmentRepository) : IAssignmentLists
    {
        public async Task<(Assignment? List, string? Problem)> ReplaceAsync(Assignment? current, IReadOnlyList<AssigneeRequest>? requested, string[] types, string unknown)
        {
            var (wanted, problem) = await CheckAsync(requested ?? [], types, unknown);
            if (problem is not null)
                return (current, problem);
            if (wanted!.Count == 0)
            {
                if (current is not null)
                    assignmentRepository.Delete(current);
                return (null, null);
            }
            var list = current ?? new Assignment { Createdat = DateTime.UtcNow };
            static bool Same(Assignee row, Target t) =>
                row.Assigneetype == t.Type && row.Userid == t.UserId && row.Positionid == t.PositionId && row.Departmentid == t.DepartmentId;
            foreach (var old in list.Assignees.Where(r => !wanted.Any(w => Same(r, w))).ToList())
                list.Assignees.Remove(old);
            foreach (var kept in list.Assignees)
                kept.Isexcluded = wanted.First(w => Same(kept, w)).Excluded;
            foreach (var t in wanted.Where(w => !list.Assignees.Any(r => Same(r, w))).ToList())
                list.Assignees.Add(new Assignee
                {
                    Assigneetype = t.Type, Userid = t.UserId, Positionid = t.PositionId, Departmentid = t.DepartmentId,
                    Isexcluded = t.Excluded, Createdat = DateTime.UtcNow
                });
            return (list, null);
        }

        /// <summary>A new list with the same rows (a copied holder's: a ticket move copied into a project), not saved.</summary>
        public static Assignment CopyOf(Assignment list)
        {
            var now = DateTime.UtcNow;
            return new Assignment
            {
                Id = Guid.NewGuid(),
                Createdat = now,
                Assignees = list.Assignees.Select(a => new Assignee
                {
                    Id = Guid.NewGuid(), Assigneetype = a.Assigneetype, Userid = a.Userid, Positionid = a.Positionid,
                    Departmentid = a.Departmentid, Isexcluded = a.Isexcluded, Createdat = now
                }).ToList()
            };
        }

        // A requested target, checked: a known type with the one Id it needs (DB CHECK) pointing at an active record.
        private sealed record Target(string Type, Guid? UserId, Guid? PositionId, Guid? DepartmentId, bool Excluded);

        private async Task<(List<Target>? Targets, string? Problem)> CheckAsync(IReadOnlyList<AssigneeRequest> requested, string[] types, string unknown)
        {
            var wanted = new List<Target>();
            foreach (var target in requested)
            {
                var type = target.Type;
                if (type is null || !types.Contains(type))
                    return (null, unknown);
                Guid? user = null, position = null, department = null;
                switch (type)
                {
                    case "User":
                        if (target.UserId is not Guid u || !await userRepository.AnyAsync(x => x.Id == u && !x.Isdeleted))
                            return (null, Text.Of("assignments.chosenPersonNotFound"));
                        user = u;
                        break;
                    case "Position":
                        if (target.PositionId is not Guid p || !await positionRepository.AnyAsync(x => x.Id == p && !x.Isdeleted))
                            return (null, Text.Of("assignments.chosenPositionNotFound"));
                        position = p;
                        break;
                    case "Department":
                    case "DepartmentTree":
                    case "DepartmentManager":
                        if (target.DepartmentId is not Guid d || !await departmentRepository.AnyAsync(x => x.Id == d && !x.Isdeleted))
                            return (null, Text.Of("assignments.chosenDepartmentNotFound"));
                        department = d;
                        break;
                }
                var row = new Target(type, user, position, department, target.Excluded);
                if (wanted.Any(w => w with { Excluded = row.Excluded } == row))
                    return (null, Text.Of("assignments.chosenTwice"));
                wanted.Add(row);
            }
            return (wanted, null);
        }
    }
}
