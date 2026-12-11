using App.Application.Contracts.Persistence;
using App.Domain.Enums;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace App.Application.Features.Audit
{
    // ---- What the Audit log screen gets ----------------------------------------------------------

    /// <summary>The latest changes of the administration, newest first (one entry per save), and how many there are.</summary>
    public record AuditDto
    {
        public int Total { get; set; }
        public int Take { get; set; }
        public List<int> Takes { get; set; } = new();
        /// <summary>The areas it can be narrowed to (AuditAreas), in order.</summary>
        public List<string> Areas { get; set; } = new();
        public List<AuditChangeDto> Changes { get; set; } = new();
        /// <summary>Area "Sign-ins" (AuditAreas.SignIns): the sign-in events instead of the changes, the latest first.</summary>
        public List<App.Application.Features.Auth.SignInEventDto> SignIns { get; set; } = new();
    }

    /// <summary>One save: who, when, and the rows it changed.</summary>
    public record AuditChangeDto
    {
        public DateTime At { get; set; }
        public Guid ActorId { get; set; }
        public string ActorName { get; set; } = string.Empty;
        public List<AuditItemDto> Items { get; set; } = new();
    }

    /// <summary>One row: its area and kind ("Processes", "Step"), what happened, what it is called today, the changed columns.</summary>
    public record AuditItemDto
    {
        public string Area { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        /// <summary>Added, Modified or Deleted.</summary>
        public string Operation { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public List<AuditFieldDto> Fields { get; set; } = new();
    }

    /// <summary>A changed column: its name as people read it, the value before and after (an Id named by its row).</summary>
    public record AuditFieldDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Old { get; set; }
        public string? New { get; set; }
    }

    public record AuditQuery
    {
        public int Take { get; set; } = 100;
        /// <summary>One area (AuditAreas); null: all.</summary>
        public string? Area { get; set; }
        /// <summary>One person's changes; null: everyone's.</summary>
        public Guid? Person { get; set; }
    }

    /// <summary>The audited tables by area, and what one row of each is called (the one place for it).</summary>
    public static class AuditAreas
    {
        // What one row of each is called is in the language files, "audit.kinds.<Table>" (TextTests checks every table has it).
        public static readonly IReadOnlyList<(string Area, string Table)> Tables =
        [
            ("Processes", "TemplateWorkflows"),
            ("Processes", "TemplateWorkflowSteps"),
            ("Processes", "TemplateWorkflowStepActions"),
            ("Processes", "TemplateWorkflowTransitions"),
            ("Processes", "TemplateWorkflowFields"),
            ("Processes", "TemplateWorkflowStepFields"),
            ("Processes", "TemplateWorkflowVersions"),
            ("Processes", "TemplateWorkflowSchedules"),
            ("Processes", "TemplateWorkflowRelations"),
            ("Processes", "TemplateWorkflowGroups"),
            ("Lists", "Assignments"),
            ("Lists", "Assignees"),
            ("Permissions", "Permissions"),
            ("Organization", "Departments"),
            ("Organization", "Positions"),
            ("Organization", "Users"),
            ("Delegations", "Delegations"),
            // Work tracking: a project's settings and the definitions every project shares (tickets keep their own history).
            ("Projects", "Projects"),
            ("Projects", "TicketSetups"),
            ("Projects", "TicketSetupTypes"),
            ("Projects", "TicketSetupFields"),
            ("Projects", "ProjectFeatures"),
            ("Projects", "ProjectCategories"),
            ("Projects", "ProjectTemplates"),
            ("Projects", "ProjectTemplateTypes"),
            ("Projects", "ProjectTemplateFeatures"),
            ("Projects", "ProjectBoardColumns"),
            ("Projects", "ProjectBoardColumnStatuses"),
            ("Projects", "TicketTypes"),
            ("Projects", "TicketPriorities"),
            ("Projects", "TicketResolutions"),
            ("Projects", "ProjectVersions"),
            ("Projects", "ProjectComponents"),
            ("Projects", "TicketStatuses"),
            ("Projects", "TicketWorkflows"),
            ("Projects", "TicketWorkflowTransitions"),
            ("Assistant", "AssistantMachines"),
            ("Business calendar", "BusinessCalendars"),
            ("Business calendar", "BusinessCalendarHours"),
            ("Business calendar", "BusinessCalendarHolidays"),
            ("Company settings", "CompanySettings"),
        ];

        public static IReadOnlyList<string> Names => Tables.Select(t => t.Area).Distinct().ToList();

        /// <summary>Not a table's changes: who signed in, failed, was locked out (SignInEvents), last in the list.</summary>
        public const string SignIns = "Sign-ins";
    }

    public interface IAuditService
    {
        Task<ServiceResult<AuditDto>> GetAsync(AuditQuery query);
    }

    /// <summary>
    /// Administration → Audit log (administrators; the controller checks): who changed what in the administration, when.
    /// The log keeps Ids and values; names are read live (IAuditLogStore.NamesAsync), so it holds no one's name.
    /// </summary>
    public class AuditService(IAuditLogStore store, App.Application.Features.Auth.ISignInAdmin signIns) : IAuditService
    {
        private static readonly int[] TakeOptions = [100, 500, 1000];

        public async Task<ServiceResult<AuditDto>> GetAsync(AuditQuery query)
        {
            var take = TakeOptions.Contains(query.Take) ? query.Take : TakeOptions[0];
            List<string> areas = [.. AuditAreas.Names, AuditAreas.SignIns];
            if (query.Area == AuditAreas.SignIns)
            {
                var events = await signIns.HistoryAsync(take, query.Person);
                if (events.IsFail)
                    return ServiceResult<AuditDto>.Fail(events.ErrorMessage, events.Status);
                return ServiceResult<AuditDto>.Success(new AuditDto
                {
                    Total = events.Data.Count,
                    Take = take,
                    Takes = TakeOptions.ToList(),
                    Areas = areas,
                    SignIns = events.Data
                });
            }
            var tables = query.Area is null ? null : AuditAreas.Tables.Where(t => t.Area == query.Area).Select(t => t.Table).ToList();
            if (tables is { Count: 0 })
                return ServiceResult<AuditDto>.Fail(App.Application.Texts.Text.Of("audit.unknownArea"));
            var (sets, total) = await store.LatestAsync(take, query.Person, tables);

            // Every row, every Id in a changed value that points to a row, and every actor: named in one go.
            var parsed = sets.SelectMany(s => s.Rows).ToDictionary(r => r.Id, r => Parse(r.Changes));
            var wanted = new List<(string, Guid)>();
            wanted.AddRange(sets.Select(s => ("Actors", s.ActorId)));
            foreach (var row in sets.SelectMany(s => s.Rows))
            {
                wanted.Add((row.Tablename, row.Rowid));
                foreach (var (column, (old, now)) in parsed[row.Id])
                    if (TargetOf(row.Tablename, column) is string target)
                        foreach (var value in new[] { old, now })
                            if (Guid.TryParse(value, out var id))
                                wanted.Add((target, id));
            }
            var names = await store.NamesAsync(wanted);

            return ServiceResult<AuditDto>.Success(new AuditDto
            {
                Total = total,
                Take = take,
                Takes = TakeOptions.ToList(),
                Areas = areas,
                Changes = sets.Select(s => new AuditChangeDto
                {
                    At = s.At,
                    ActorId = s.ActorId,
                    ActorName = names.GetValueOrDefault(("Actors", s.ActorId), App.Application.Texts.Text.Of("permissions.deletedPerson")),
                    Items = s.Rows
                        .OrderBy(r => AuditAreas.Tables.ToList().FindIndex(t => t.Table == r.Tablename))
                        .Select(r =>
                        {
                            var kind = AuditAreas.Tables.FirstOrDefault(t => t.Table == r.Tablename);
                            return new AuditItemDto
                            {
                                Area = kind.Area ?? "Other",
                                Kind = App.Application.Texts.Text.Find("audit.kinds." + r.Tablename) ?? r.Tablename,
                                Operation = r.Operation.ToString(),
                                Name = names.GetValueOrDefault((r.Tablename, r.Rowid)) ?? NameFromValues(parsed[r.Id]) ?? (r.Operation == AuditOperation.Deleted ? App.Application.Texts.Text.Of("audit.deleted") : "—"),
                                // A value that was and stays empty says nothing.
                                Fields = parsed[r.Id].Where(f => f.Value.Old is not null || f.Value.New is not null).Select(f =>
                                {
                                    var target = TargetOf(r.Tablename, f.Key);
                                    string? Show(string? v) => v is null ? null
                                        : target is not null && Guid.TryParse(v, out var id) ? names.GetValueOrDefault((target, id), v) : v;
                                    return new AuditFieldDto { Name = Words(f.Key), Old = Show(f.Value.Old), New = Show(f.Value.New) };
                                }).ToList()
                            };
                        }).ToList()
                }).ToList()
            });
        }

        // {"Column": [old, new]} → column → (old, new) as text.
        private static Dictionary<string, (string? Old, string? New)> Parse(string? changes)
        {
            var result = new Dictionary<string, (string?, string?)>();
            if (string.IsNullOrEmpty(changes))
                return result;
            using var document = JsonDocument.Parse(changes);
            foreach (var column in document.RootElement.EnumerateObject())
            {
                var pair = column.Value.EnumerateArray().Select(Text).ToArray();
                result[column.Name] = (pair.ElementAtOrDefault(0), pair.ElementAtOrDefault(1));
            }
            return result;
        }

        private static string? Text(JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.String => value.GetString(),
            JsonValueKind.True => App.Application.Texts.Text.Of("audit.yes"),
            JsonValueKind.False => App.Application.Texts.Text.Of("audit.no"),
            _ => value.GetRawText()
        };

        // A removed row (no longer in its table) is named by its own values when it had a name.
        private static string? NameFromValues(Dictionary<string, (string? Old, string? New)> values)
        {
            foreach (var column in new[] { "Name", "ActionName", "Label", "Code" })
                if (values.TryGetValue(column, out var v) && (v.New ?? v.Old) is string name)
                    return name;
            return null;
        }

        // Columns that hold another row's Id without a mapped foreign key: the table they point to.
        private static readonly Dictionary<string, string> Points = new(StringComparer.OrdinalIgnoreCase)
        {
            ["UserId"] = "Users", ["PositionId"] = "Positions", ["DepartmentId"] = "Departments",
            ["OnBehalfOfUserId"] = "Users", ["FromUserId"] = "Users", ["ManagerUserId"] = "Users",
            ["TemplateWorkflowId"] = "TemplateWorkflows", ["GroupId"] = "TemplateWorkflowGroups", ["TemplateWorkflowStepId"] = "TemplateWorkflowSteps",
            ["TemplateWorkflowStepActionId"] = "TemplateWorkflowStepActions", ["TemplateWorkflowFieldId"] = "TemplateWorkflowFields",
            ["FromStepId"] = "TemplateWorkflowSteps", ["ToStepId"] = "TemplateWorkflowSteps", ["TimerActionId"] = "TemplateWorkflowStepActions",
            ["AssignmentId"] = "Assignments", ["WatchAssignmentId"] = "Assignments",
            ["ParentTemplateWorkflowStepId"] = "TemplateWorkflowSteps", ["ChildTemplateWorkflowId"] = "TemplateWorkflows",
            ["ProjectId"] = "Projects", ["LeadUserId"] = "Users", ["TicketTypeId"] = "TicketTypes", ["TicketWorkflowId"] = "TicketWorkflows",
            ["TicketStatusId"] = "TicketStatuses", ["ProjectBoardColumnId"] = "ProjectBoardColumns", ["InitialStatusId"] = "TicketStatuses",
            ["FromStatusId"] = "TicketStatuses", ["ToStatusId"] = "TicketStatuses",
        };

        private string? TargetOf(string table, string column) => store.Referenced(table, column) ?? Points.GetValueOrDefault(column);

        // A column's words in the language files ("audit.columns.<Column>": the ones people know by another name, and the common ones);
        // any other column's from its name, "ActionName" → "Action name".
        private static string Words(string column)
        {
            if (App.Application.Texts.Text.Find("audit.columns." + column) is string known)
                return known;
            var trimmed = column.EndsWith("Id") && column.Length > 2 ? column[..^2] : column;
            var words = Regex.Replace(trimmed, "(?<=[a-z])(?=[A-Z])", " ");
            return words.Length == 0 ? column : char.ToUpperInvariant(words[0]) + words[1..].ToLowerInvariant();
        }
    }
}
