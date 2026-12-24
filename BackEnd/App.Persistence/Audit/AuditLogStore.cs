using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Persistence.Engines;
using App.Repositories;
using Microsoft.EntityFrameworkCore;

namespace App.Persistence.Audit
{
    /// <summary>
    /// The audit log as the screen reads it: saves grouped (the rows of one save share their moment), and the names
    /// rows have today - read live: a row is named as it is now, its changes show what it was.
    /// </summary>
    public sealed class AuditLogStore(AppDbContext context, DatabaseEngine engine) : IAuditLogStore
    {
        // How a table's row is named (SQL over its row, alias t; a table not here has no name). Written once for every
        // database: names in double quotes, CONCAT and COALESCE; text beyond ASCII through the engine (T).
        private static Dictionary<string, string> NameOf(DatabaseEngine e)
        {
            string T(string text) => e.Text(text);
            const string user = "CONCAT(u.\"FirstName\", ' ', u.\"LastName\")";
            return new()
            {
                ["TemplateWorkflows"] = "t.\"Name\"",
                ["TemplateWorkflowGroups"] = "t.\"Name\"",
                ["TemplateWorkflowSteps"] = "t.\"Name\"",
                ["TemplateWorkflowStepActions"] = "t.\"ActionName\"",
                ["TemplateWorkflowFields"] = "t.\"Label\"",
                ["TemplateWorkflowVersions"] = "CONCAT('v', t.\"Number\")",
                ["TemplateWorkflowSchedules"] = "CONCAT('Schedule (', t.\"Repeat\", ')')",
                ["TemplateWorkflowRelations"] =
                    "CONCAT(COALESCE((SELECT s.\"Name\" FROM \"TemplateWorkflowSteps\" s WHERE s.\"Id\" = t.\"ParentTemplateWorkflowStepId\"), '?'), ' starts ', "
                    + "COALESCE((SELECT w.\"Name\" FROM \"TemplateWorkflows\" w WHERE w.\"Id\" = t.\"ChildTemplateWorkflowId\"), '?'))",
                ["TemplateWorkflowTransitions"] =
                    "CONCAT(COALESCE((SELECT f.\"Name\" FROM \"TemplateWorkflowSteps\" f WHERE f.\"Id\" = t.\"FromStepId\"), '?'), " + T(" → ") + ", "
                    + "COALESCE((SELECT s.\"Name\" FROM \"TemplateWorkflowSteps\" s WHERE s.\"Id\" = t.\"ToStepId\"), '?'))",
                ["Assignments"] =
                    "COALESCE((SELECT MIN(CONCAT('Step \"', s.\"Name\", '\": who does it')) FROM \"TemplateWorkflowSteps\" s WHERE s.\"AssignmentId\" = t.\"Id\"), "
                    + "(SELECT MIN(CONCAT('Step \"', s.\"Name\", '\": watchers')) FROM \"TemplateWorkflowSteps\" s WHERE s.\"WatchAssignmentId\" = t.\"Id\"), "
                    + "(SELECT MIN(CONCAT('Permission ', p.\"Code\")) FROM \"Permissions\" p WHERE p.\"AssignmentId\" = t.\"Id\"), "
                    + "(SELECT MIN(CONCAT('Ticket move \"', m.\"Name\", '\": who may take it')) FROM \"TicketWorkflowTransitions\" m WHERE m.\"AssignmentId\" = t.\"Id\"), "
                    + "CASE WHEN EXISTS (SELECT 1 FROM \"Delegations\" d WHERE d.\"AssignmentId\" = t.\"Id\") THEN 'Delegation' END, "
                    + "CASE WHEN EXISTS (SELECT 1 FROM \"WorkflowSteps\" w WHERE w.\"DelegationAssignmentId\" = t.\"Id\") THEN 'A running step''s delegates' END, "
                    + "'A list')",
                ["Assignees"] =
                    "CONCAT(CASE t.\"AssigneeType\" "
                    + "WHEN 'User' THEN (SELECT " + user + " FROM \"Users\" u WHERE u.\"Id\" = t.\"UserId\") "
                    + "WHEN 'Position' THEN CONCAT('Position: ', (SELECT p.\"Name\" FROM \"Positions\" p WHERE p.\"Id\" = t.\"PositionId\")) "
                    + "WHEN 'Department' THEN CONCAT('Department: ', (SELECT d.\"Name\" FROM \"Departments\" d WHERE d.\"Id\" = t.\"DepartmentId\")) "
                    + "WHEN 'DepartmentTree' THEN CONCAT('Department: ', (SELECT d.\"Name\" FROM \"Departments\" d WHERE d.\"Id\" = t.\"DepartmentId\"), ' and its sub-departments') "
                    + "WHEN 'DepartmentManager' THEN CONCAT('Manager of ', (SELECT d.\"Name\" FROM \"Departments\" d WHERE d.\"Id\" = t.\"DepartmentId\")) "
                    + "ELSE t.\"AssigneeType\" END, CASE WHEN t.\"IsExcluded\" = '1' THEN ' (denied)' ELSE '' END)",
                ["Permissions"] = "CONCAT(t.\"Code\", "
                    + "COALESCE((SELECT CONCAT(" + T(" · ") + ", w.\"Name\") FROM \"TemplateWorkflows\" w WHERE w.\"Id\" = t.\"TemplateWorkflowId\"), ''), "
                    + "COALESCE((SELECT CONCAT(" + T(" · ") + ", p.\"Name\") FROM \"Projects\" p WHERE p.\"Id\" = t.\"ProjectId\"), ''))",
                ["Projects"] = "CONCAT(t.\"Code\", " + T(" · ") + ", t.\"Name\")",
                ["ProjectBoardColumns"] =
                    "CONCAT(COALESCE((SELECT p.\"Code\" FROM \"Projects\" p WHERE p.\"Id\" = t.\"ProjectId\"), '?'), " + T(" · ") + ", t.\"Name\")",
                ["TicketSetups"] = "t.\"Name\"",
                ["ProjectTemplates"] = "t.\"Name\"",
                ["ProjectCategories"] = "t.\"Name\"",
                ["TicketTypes"] = "t.\"Name\"",
                ["TicketPriorities"] = "t.\"Name\"",
                ["TicketResolutions"] = "t.\"Name\"",
                ["ProjectVersions"] =
                    "CONCAT(COALESCE((SELECT p.\"Code\" FROM \"Projects\" p WHERE p.\"Id\" = t.\"ProjectId\"), '?'), " + T(" · ") + ", t.\"Name\")",
                ["ProjectComponents"] =
                    "CONCAT(COALESCE((SELECT p.\"Code\" FROM \"Projects\" p WHERE p.\"Id\" = t.\"ProjectId\"), '?'), " + T(" · ") + ", t.\"Name\")",
                ["TicketStatuses"] = "t.\"Name\"",
                ["AssistantMachines"] = "t.\"Name\"",
                ["BusinessCalendars"] = "t.\"TimeZone\"",
                ["BusinessCalendarHours"] = "CONCAT(t.\"Weekday\", ' ', t.\"StartTime\", '-', t.\"EndTime\")",
                ["BusinessCalendarHolidays"] = "t.\"Name\"",
                ["CompanySettings"] = "t.\"Language\"",
                ["TicketWorkflows"] = "t.\"Name\"",
                ["TicketWorkflowTransitions"] =
                    "CONCAT(COALESCE((SELECT w.\"Name\" FROM \"TicketWorkflows\" w WHERE w.\"Id\" = t.\"TicketWorkflowId\"), '?'), ': ', t.\"Name\")",
                ["Departments"] = "t.\"Name\"",
                ["Positions"] = "t.\"Name\"",
                ["Users"] = "CONCAT(t.\"FirstName\", ' ', t.\"LastName\")",
                ["Actors"] = "COALESCE((SELECT " + user + " FROM \"Users\" u WHERE u.\"Id\" = t.\"Id\"), t.\"ActorType\")",
                ["Delegations"] = "CONCAT('Delegation of ', COALESCE((SELECT " + user + " FROM \"Users\" u WHERE u.\"Id\" = t.\"FromUserId\"), '?'))",
            };
        }

        // A row of these tables is known by the first part of its key: named as that row.
        private static readonly Dictionary<string, string> NamedAs = new()
        {
            ["TemplateWorkflowStepFields"] = "TemplateWorkflowSteps",
            ["TicketSetupTypes"] = "TicketSetups",
            ["TicketSetupFields"] = "TicketSetups",
            ["ProjectFeatures"] = "Projects",
            ["ProjectTemplateTypes"] = "ProjectTemplates",
            ["ProjectTemplateFeatures"] = "ProjectTemplates",
            ["ProjectBoardColumnStatuses"] = "Projects"
        };

        public async Task<(List<AuditChangeSet> Sets, int Total)> LatestAsync(int take, Guid? actorId, IReadOnlyCollection<string>? tables)
        {
            var query = context.AuditLogs.AsNoTracking().AsQueryable();
            if (actorId is Guid actor)
                query = query.Where(a => a.Actorid == actor);
            if (tables is not null)
                query = query.Where(a => tables.Contains(a.Tablename));
            var saves = query.GroupBy(a => new { a.Actorid, a.Createdat }).Select(g => g.Key);
            var total = await saves.CountAsync();
            var latest = await saves.OrderByDescending(s => s.Createdat).Take(take).ToListAsync();
            var moments = latest.Select(s => s.Createdat).Distinct().ToList();
            var rows = await query.Where(a => moments.Contains(a.Createdat)).ToListAsync();
            var sets = latest
                .Select(s => new AuditChangeSet(s.Actorid, DateTime.SpecifyKind(s.Createdat, DateTimeKind.Utc),
                    rows.Where(r => r.Actorid == s.Actorid && r.Createdat == s.Createdat).ToList()))
                .ToList();
            return (sets, total);
        }

        public async Task<IReadOnlyDictionary<(string Table, Guid Id), string>> NamesAsync(IEnumerable<(string Table, Guid Id)> rows)
        {
            var names = new Dictionary<(string, Guid), string>();
            var nameOf = NameOf(engine);
            foreach (var group in rows.Distinct().GroupBy(r => r.Table))
            {
                var table = NamedAs.GetValueOrDefault(group.Key, group.Key);
                if (!nameOf.TryGetValue(table, out var name))
                    continue;
                var ids = group.Select(r => r.Id).Distinct().ToList();
                foreach (var chunk in ids.Chunk(500))
                {
                    // {0}, {1}...: EF makes them the database's own parameters. An empty name is no name.
                    var sql = $"SELECT t.\"Id\" AS \"Id\", NULLIF({name}, '') AS \"Name\" FROM \"{table}\" t "
                        + $"WHERE t.\"Id\" IN ({string.Join(", ", chunk.Select((_, i) => "{" + i + "}"))})";
                    foreach (var row in await context.Database.SqlQueryRaw<NameRow>(sql, chunk.Cast<object>().ToArray()).ToListAsync())
                        if (row.Name is not null)
                            names[(group.Key, row.Id)] = row.Name;
                }
            }
            return names;
        }

        public string? Referenced(string table, string column)
        {
            var entity = context.Model.GetEntityTypes().FirstOrDefault(e => e.GetTableName() == table);
            var property = entity?.GetProperties().FirstOrDefault(p => p.GetColumnName() == column);
            return property?.GetContainingForeignKeys().FirstOrDefault()?.PrincipalEntityType.GetTableName();
        }

        public Task<int> DeleteOlderThanAsync(DateTime cutoffUtc) =>
            context.AuditLogs.Where(a => a.Createdat < cutoffUtc).ExecuteDeleteAsync();

        public sealed class NameRow
        {
            public Guid Id { get; set; }
            public string? Name { get; set; }
        }
    }
}
