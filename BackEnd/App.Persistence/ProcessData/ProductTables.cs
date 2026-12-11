using App.Application.Features.Engine;
using App.Application.Features.Processes;
using App.Persistence.Engines;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using Rows = App.Sdk.Tables;

namespace App.Persistence.ProcessData
{
    /// <summary>
    /// The product's tables as process code reads them (IProductTables): every table but the chat's, a row without its
    /// sign-in secrets (password, security stamp, two-step key, recovery codes, a computer's key, a phone's token - user
    /// decision 2026-11-09: the SDK class has no property for them, so they are never selected). Each App.Sdk.Tables class is
    /// "SELECT its properties FROM its table" (EF SqlQuery), so LINQ written on it is added to that SQL
    /// and runs on the database. The class's properties are the column list; a table only has to be
    /// named here. If a column is renamed one day, its old name is given back here ("NewName AS OldName")
    /// and process code does not notice. The SQL is written once for every database: names in double quotes,
    /// the few differences (a yes/no value, the type of an id or a moment) from the engine. They are read on the process data's
    /// context (ProcessQueries), so one query joins them with the process's models.
    /// </summary>
    public sealed class ProductTables(ProcessQueries queries, IProcessCatalog catalog, DatabaseEngine engine) : IProductTables
    {
        // Each row: the table it comes from and, when it is not that table as it is, the query that stands for it (a row
        // the SDK keeps whose table moved).
        private static readonly Dictionary<Type, (string Table, Func<DatabaseEngine, string>? Query)> Tables = new()
        {
            // Username is the e-mail since 0050 (the sign-in name); the sign-in columns (password, stamp, two-step key,
            // recovery codes) are never part of it.
            [typeof(Rows.User)] = ("Users", _ => """SELECT u."Id", u."Email" AS "Username", u."Email", u."FirstName", u."LastName", u."PositionId", """
                + """u."IsDeleted", u."CreatedAt", u."UpdatedAt", u."Availability", u."PhotoFileId" FROM "Users" u"""),
            [typeof(Rows.Position)] = ("Positions", null),
            [typeof(Rows.Department)] = ("Departments", null),
            // A delegation's delegates are a list since 0028: ToUserId is its first person (Guid.Empty when it names none).
            [typeof(Rows.Delegation)] = ("Delegations", _ => """SELECT d."Id", d."FromUserId", (SELECT a."UserId" FROM "Assignees" a """
                + """WHERE a."AssignmentId" = d."AssignmentId" AND a."AssigneeType" = 'User' AND a."IsExcluded" = '0' """
                + """ORDER BY a."CreatedAt" OFFSET 0 ROWS FETCH NEXT 1 ROWS ONLY) AS "ToUserId", d."StartDate", d."EndDate", d."IsDeleted", """
                + """d."CreatedAt", d."AssignmentId", d."UpdatedAt" FROM "Delegations" d"""),
            [typeof(Rows.Permission)] = ("Permissions", null),
            // The SDK rows of a rule's people, positions and departments read from its assignment (0027).
            [typeof(Rows.UserPermission)] = ("Assignees", e => Grant(e, "UserId", "User")),
            [typeof(Rows.PositionPermission)] = ("Assignees", e => Grant(e, "PositionId", "Position")),
            [typeof(Rows.DepartmentPermission)] = ("Assignees", e => Grant(e, "DepartmentId", "Department")),
            [typeof(Rows.TemplateWorkflow)] = ("TemplateWorkflows", null),
            [typeof(Rows.TemplateWorkflowStep)] = ("TemplateWorkflowSteps", null),
            [typeof(Rows.TemplateWorkflowStepAction)] = ("TemplateWorkflowStepActions", null),
            // The SDK row of a step's assignees (one row per target, with its step) read from the assignments (0026).
            [typeof(Rows.TemplateWorkflowStepAssignee)] = ("Assignees", _ => """SELECT a."Id", s."Id" AS "TemplateWorkflowStepId", a."AssigneeType", """
                + """a."UserId", a."PositionId", a."DepartmentId", a."CreatedAt" FROM "Assignees" a """
                + """JOIN "TemplateWorkflowSteps" s ON s."AssignmentId" = a."AssignmentId" """),
            [typeof(Rows.TemplateWorkflowTransition)] = ("TemplateWorkflowTransitions", null),
            [typeof(Rows.TemplateWorkflowField)] = ("TemplateWorkflowFields", null),
            [typeof(Rows.TemplateWorkflowStepField)] = ("TemplateWorkflowStepFields", null),
            [typeof(Rows.WorkflowInstance)] = ("WorkflowInstances", null),
            [typeof(Rows.WorkflowStep)] = ("WorkflowSteps", null),
            [typeof(Rows.UploadedFile)] = ("Files", null),
            // Who took it is an actor since 0029: the SDK row keeps UserId - the person, none (Guid.Empty) when not one.
            [typeof(Rows.WorkflowStepAction)] = ("WorkflowStepActions", _ => """SELECT a."Id", a."TemplateWorkflowStepActionId", u."Id" AS "UserId", """
                + """a."CreatedAt", a."ActorId" FROM "WorkflowStepActions" a LEFT JOIN "Users" u ON u."Id" = a."ActorId" """),
            // SDK 1.17 (2026-11-09): every other table but the chat's (its conversations and meetings); a row without its sign-in secrets.
            [typeof(Rows.Actor)] = ("Actors", null),
            [typeof(Rows.Assignment)] = ("Assignments", null),
            [typeof(Rows.Assignee)] = ("Assignees", null),
            [typeof(Rows.SignInEvent)] = ("SignInEvents", null),
            [typeof(Rows.UserDevice)] = ("UserDevices", null),
            [typeof(Rows.NotificationRead)] = ("NotificationReads", null),
            [typeof(Rows.AuditLog)] = ("AuditLogs", null),
            [typeof(Rows.AssistantMachine)] = ("AssistantMachines", null),
            [typeof(Rows.BusinessCalendar)] = ("BusinessCalendars", null),
            [typeof(Rows.BusinessCalendarHour)] = ("BusinessCalendarHours", null),
            [typeof(Rows.BusinessCalendarHoliday)] = ("BusinessCalendarHolidays", null),
            [typeof(Rows.CompanySetting)] = ("CompanySettings", null),
            [typeof(Rows.TemplateWorkflowGroup)] = ("TemplateWorkflowGroups", null),
            [typeof(Rows.TemplateWorkflowRelation)] = ("TemplateWorkflowRelations", null),
            [typeof(Rows.TemplateWorkflowSchedule)] = ("TemplateWorkflowSchedules", null),
            [typeof(Rows.TemplateWorkflowVersion)] = ("TemplateWorkflowVersions", null),
            [typeof(Rows.Project)] = ("Projects", null),
            [typeof(Rows.ProjectBoardColumn)] = ("ProjectBoardColumns", null),
            [typeof(Rows.ProjectBoardColumnStatus)] = ("ProjectBoardColumnStatuses", null),
            [typeof(Rows.ProjectCategory)] = ("ProjectCategories", null),
            [typeof(Rows.ProjectComponent)] = ("ProjectComponents", null),
            [typeof(Rows.ProjectFeature)] = ("ProjectFeatures", null),
            [typeof(Rows.ProjectFilter)] = ("ProjectFilters", null),
            [typeof(Rows.ProjectFormerCode)] = ("ProjectFormerCodes", null),
            [typeof(Rows.ProjectLabel)] = ("ProjectLabels", null),
            [typeof(Rows.ProjectSprint)] = ("ProjectSprints", null),
            [typeof(Rows.ProjectTemplate)] = ("ProjectTemplates", null),
            [typeof(Rows.ProjectTemplateFeature)] = ("ProjectTemplateFeatures", null),
            [typeof(Rows.ProjectTemplateType)] = ("ProjectTemplateTypes", null),
            [typeof(Rows.ProjectTicket)] = ("ProjectTickets", null),
            [typeof(Rows.ProjectTicketChange)] = ("ProjectTicketChanges", null),
            [typeof(Rows.ProjectTicketChangeItem)] = ("ProjectTicketChangeItems", null),
            [typeof(Rows.ProjectTicketComment)] = ("ProjectTicketComments", null),
            [typeof(Rows.ProjectTicketCommentReaction)] = ("ProjectTicketCommentReactions", null),
            [typeof(Rows.ProjectTicketComponent)] = ("ProjectTicketComponents", null),
            [typeof(Rows.ProjectTicketFieldValue)] = ("ProjectTicketFieldValues", null),
            [typeof(Rows.ProjectTicketFile)] = ("ProjectTicketFiles", null),
            [typeof(Rows.ProjectTicketFormerKey)] = ("ProjectTicketFormerKeys", null),
            [typeof(Rows.ProjectTicketLabel)] = ("ProjectTicketLabels", null),
            [typeof(Rows.ProjectTicketLink)] = ("ProjectTicketLinks", null),
            [typeof(Rows.ProjectTicketMention)] = ("ProjectTicketMentions", null),
            [typeof(Rows.ProjectTicketVersion)] = ("ProjectTicketVersions", null),
            [typeof(Rows.ProjectTicketVote)] = ("ProjectTicketVotes", null),
            [typeof(Rows.ProjectTicketWebLink)] = ("ProjectTicketWebLinks", null),
            [typeof(Rows.ProjectTicketWorklog)] = ("ProjectTicketWorklogs", null),
            [typeof(Rows.ProjectVersion)] = ("ProjectVersions", null),
            [typeof(Rows.TicketField)] = ("TicketFields", null),
            [typeof(Rows.TicketFieldOption)] = ("TicketFieldOptions", null),
            [typeof(Rows.TicketLinkType)] = ("TicketLinkTypes", null),
            [typeof(Rows.TicketPriority)] = ("TicketPriorities", null),
            [typeof(Rows.TicketResolution)] = ("TicketResolutions", null),
            [typeof(Rows.TicketSetup)] = ("TicketSetups", null),
            [typeof(Rows.TicketSetupField)] = ("TicketSetupFields", null),
            [typeof(Rows.TicketSetupType)] = ("TicketSetupTypes", null),
            [typeof(Rows.TicketStatus)] = ("TicketStatuses", null),
            [typeof(Rows.TicketType)] = ("TicketTypes", null),
            [typeof(Rows.TicketWorkflow)] = ("TicketWorkflows", null),
            [typeof(Rows.TicketWorkflowTransition)] = ("TicketWorkflowTransitions", null),
            [typeof(Rows.TicketWorkflowPlace)] = ("TicketWorkflowPlaces", null),
            [typeof(Rows.CodeItem)] = ("CodeItems", null),
            [typeof(Rows.ProjectTicketCodeItem)] = ("ProjectTicketCodeItems", null),
        };

        /// <summary>
        /// The tables process code reads (each through one App.Sdk.Tables class or more). Every table of the model is one of
        /// them but the chat's - its conversations, messages and meetings (user decision 2026-11-09) - and the process
        /// schema's own records (process.DataModels, process.DataMigrations: bookkeeping; 2026-11-15); a new table gets its SDK
        /// class and its row above. The tests hold the model to this.
        /// </summary>
        public static IReadOnlySet<string> Offered { get; } = Tables.Values.Select(r => r.Table).ToHashSet();

        // A rule's rows of one level as the old grant table had them: IsGranted = not left out; no UpdatedAt any more.
        private static string Grant(DatabaseEngine e, string column, string type) =>
            "SELECT a.\"" + column + "\", p.\"Id\" AS \"PermissionId\", " + e.Bool("a.\"IsExcluded\" = '0'") + " AS \"IsGranted\", "
            + "a.\"CreatedAt\", CAST(NULL AS " + e.TimeType + ") AS \"UpdatedAt\" FROM \"Assignees\" a "
            + "JOIN \"Permissions\" p ON p.\"AssignmentId\" = a.\"AssignmentId\" WHERE a.\"AssigneeType\" = '" + type + "'";

        // The rows whose soft-delete flag was IsActive until migration 0039: the SDK keeps that property (it only
        // grows) and it is worked out from IsDeleted, so process code written against it reads what it always did.
        private static readonly HashSet<Type> SoftDeleted =
        [
            typeof(Rows.User), typeof(Rows.Position), typeof(Rows.Department), typeof(Rows.Delegation),
            typeof(Rows.TemplateWorkflow), typeof(Rows.TemplateWorkflowField)
        ];

        /// <summary>The product table of an App.Sdk.Tables class (a process model's reference may point to it); null when not one.</summary>
        internal static string? TableOf(Type type) => Tables.TryGetValue(type, out var row) ? row.Table : null;

        private static readonly ConcurrentDictionary<(string Engine, Type Row), string> Selects = new();

        public IQueryable<T> Query<T>() where T : class =>
            queries.ProductContext.Database.SqlQueryRaw<T>(Selects.GetOrAdd((engine.Name, typeof(T)), key => Select(key.Row, engine)));

        public TForm? FormOf<TForm>(Guid instanceId) where TForm : class
        {
            var stored = Query<Rows.WorkflowInstance>()
                .Where(i => i.Id == instanceId)
                .Select(i => new { i.TemplateWorkflowId, i.FormData })
                .FirstOrDefault();
            if (stored is null)
                return null;
            var code = catalog.Processes.FirstOrDefault(p => p.TemplateId == stored.TemplateWorkflowId);
            return code?.FormType == typeof(TForm) ? (TForm)FormValues.Parse(stored.FormData).ToForm(code) : null;
        }

        private static string Select(Type type, DatabaseEngine e)
        {
            if (!Tables.TryGetValue(type, out var row))
                throw new InvalidOperationException($"{type.Name} is not a product table; use one of the App.Sdk.Tables classes.");
            // An SDK property marked [Obsolete] is no longer a column (the SDK only grows): read as NULL, or false. A
            // non-nullable Guid over a column that became nullable reads Guid.Empty (WorkflowStepAction.UserId: not a person).
            var columns = type.GetProperties().Select(p =>
            {
                var name = "\"" + p.Name + "\"";
                return p.Name == "IsActive" && SoftDeleted.Contains(type) ? e.Bool("\"IsDeleted\" = '0'") + " AS " + name
                    : p.IsDefined(typeof(ObsoleteAttribute), false) ? (p.PropertyType == typeof(bool) ? e.Bool("1 = 0") : "NULL") + " AS " + name
                    : p.PropertyType == typeof(Guid) ? "COALESCE(" + name + ", CAST('00000000-0000-0000-0000-000000000000' AS " + e.GuidType + ")) AS " + name
                    : name;
            });
            var from = row.Query is null ? $"\"{row.Table}\"" : $"({row.Query(e)}) t";
            return $"SELECT {string.Join(", ", columns)} FROM {from}";
        }
    }
}
