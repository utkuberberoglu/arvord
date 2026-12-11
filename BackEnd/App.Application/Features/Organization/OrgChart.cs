using App.Application.Texts;
using App.Domain.Entities;

namespace App.Application.Features.Organization
{
    /// <summary>
    /// The whole organization loaded for one change (tracked rows, deleted ones included) and the
    /// rules for placing things in the chart and taking them out. Whether something is in the chart
    /// is never stored; it follows from its relations (see each entity's InChart). The rules keep
    /// that true: a parent, department or manager must itself be in the chart, and taking something
    /// out empties it, so nothing hangs under an item that is outside the chart.
    /// Methods return a message for the user when a change is not allowed, otherwise null.
    /// </summary>
    public sealed class OrgChart(List<Department> departments, List<Position> positions, List<User> users)
    {
        public List<Department> Departments { get; } = departments;
        public List<Position> Positions { get; } = positions;
        public List<User> Users { get; } = users;

        public Department? ActiveDepartment(Guid? id) => Departments.FirstOrDefault(d => d.Id == id && !d.Isdeleted);
        public Position? ActivePosition(Guid? id) => Positions.FirstOrDefault(p => p.Id == id && !p.Isdeleted);
        public User? ActiveUser(Guid? id) => Users.FirstOrDefault(u => u.Id == id && !u.Isdeleted);

        public bool HasRoot => Departments.Any(d => !d.Isdeleted && d.Isroot);

        // ---- Placing -----------------------------------------------------------------------------

        public string? PlaceDepartment(Department department, Guid parentId)
        {
            if (department.Isroot)
                return Text.Of("organization.topDepartmentCannotMove");
            var parent = ActiveDepartment(parentId);
            if (parent is null)
                return Text.Of("organization.parentDepartmentNotFound");
            if (!parent.InChart)
                return Text.Of("organization.placeInChartFirst", new { name = parent.Name });
            if (ReachesUp(parentId, department.Id, Departments.ToDictionary(d => d.Id, d => d.Parentdepartmentid)))
                return Text.Of("organization.departmentUnderItself");

            department.Parentdepartmentid = parentId;
            return null;
        }

        public string? PlacePosition(Position position, Guid departmentId)
        {
            var department = ActiveDepartment(departmentId);
            if (department is null)
                return Text.Of("organization.departmentNotFound");
            if (!department.InChart)
                return Text.Of("organization.placeInChartFirst", new { name = department.Name });

            position.Departmentid = departmentId;
            return null;
        }

        public string? PlaceUser(User user, Guid positionId)
        {
            var position = ActivePosition(positionId);
            if (position is null)
                return Text.Of("organization.positionNotFound");
            if (!position.InChart)
                return Text.Of("organization.placeInChartFirst", new { name = position.Name });

            user.Positionid = positionId;
            return null;
        }

        // Null makes the position top level in its department. A manager that is below `position`
        // swaps places with it: the lower position takes over `position`'s manager and `position`
        // reports to it; every other position keeps its manager. A position outside the chart that
        // is given a manager joins the chart in the manager's department.
        public string? AssignManager(Position position, Guid? managerId)
        {
            if (managerId is not Guid id)
            {
                position.Managerpositionid = null;
                return null;
            }

            var manager = ActivePosition(id);
            if (manager is null)
                return Text.Of("organization.managerPositionNotFound");
            if (manager.Id == position.Id)
                return Text.Of("organization.positionReportsToItself");
            if (!manager.InChart)
                return Text.Of("organization.placeInChartFirst", new { name = manager.Name });

            if (ReachesUp(manager.Id, position.Id, Positions.ToDictionary(p => p.Id, p => p.Managerpositionid)))
                manager.Managerpositionid = position.Managerpositionid;
            position.Managerpositionid = manager.Id;
            if (!position.InChart)
                position.Departmentid = manager.Departmentid;
            return null;
        }

        // ---- Taking out (not deleting) -------------------------------------------------------------

        // Sub-departments move up to its parent; its positions are taken out with their people.
        public string? RemoveDepartment(Department department)
        {
            if (department.Isroot)
                return Text.Of("organization.topDepartmentStays");
            if (!department.InChart)
                return Text.Of("organization.notInChart", new { name = department.Name });

            foreach (var child in Departments.Where(d => !d.Isdeleted && d.Parentdepartmentid == department.Id))
                child.Parentdepartmentid = department.Parentdepartmentid;
            RemovePositions(Positions.Where(p => !p.Isdeleted && p.Departmentid == department.Id).ToList());
            department.Parentdepartmentid = null;
            return null;
        }

        public string? RemovePosition(Position position)
        {
            if (!position.InChart)
                return Text.Of("organization.notInChart", new { name = position.Name });
            RemovePositions([position]);
            return null;
        }

        // People in the removed positions lose their position; a position reporting to a removed one
        // reports to the nearest manager above it that stays.
        private void RemovePositions(IReadOnlyCollection<Position> removed)
        {
            var removedIds = removed.Select(p => p.Id).ToHashSet();
            var managerOf = Positions.ToDictionary(p => p.Id, p => p.Managerpositionid);

            foreach (var report in Positions.Where(p => !p.Isdeleted && !removedIds.Contains(p.Id)
                                                        && p.Managerpositionid is Guid m && removedIds.Contains(m)))
            {
                var manager = report.Managerpositionid;
                var seen = new HashSet<Guid>();
                while (manager is Guid id && removedIds.Contains(id) && seen.Add(id))
                    manager = managerOf.GetValueOrDefault(id);
                report.Managerpositionid = manager is Guid kept && removedIds.Contains(kept) ? null : manager;
            }

            foreach (var user in Users.Where(u => !u.Isdeleted && u.Positionid is Guid p && removedIds.Contains(p)))
                user.Positionid = null;

            foreach (var position in removed)
            {
                position.Departmentid = null;
                position.Managerpositionid = null;
            }
        }

        // True when walking up the parent chain from `start` reaches `target` (start itself included).
        private static bool ReachesUp(Guid start, Guid target, Dictionary<Guid, Guid?> parentOf)
        {
            var seen = new HashSet<Guid>();
            Guid? current = start;
            while (current is Guid id && seen.Add(id))
            {
                if (id == target)
                    return true;
                current = parentOf.GetValueOrDefault(id);
            }
            return false;
        }
    }
}
