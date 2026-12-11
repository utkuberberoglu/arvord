using App.Application.Texts;
using System.Linq.Expressions;
using App.Domain.Entities;

namespace App.Application.Features.Engine
{
    /// <summary>
    /// Step types (TemplateWorkflowSteps.StepType; the CHECK in AppDbContextSchema.cs lists the same values): only Start
    /// and Task. A Task step waits for someone: a WorkflowSteps row of that type without an action is an open task
    /// (there was an Approval type too; it worked exactly like Task and went with migration 0036; a Condition type - a box
    /// nobody works on that only chose a path - went on 2026-12-01: what decides a path is the path's own condition).
    /// The start waits too when a path leads back to it (the requester revises and sends again);
    /// the process's first start row, opened by no path, is the start itself and only records it.
    /// There is no end step: an action without a path - or whose paths' conditions all fail - ends its branch, and a
    /// process with no open task left is Completed. This is the one definition of "open task" (home page, flow view,
    /// engine all use it).
    /// </summary>
    public static class WorkflowStepTypes
    {
        public const string Start = "Start";
        public const string Task = "Task";

        /// <summary>The types whose rows wait for an action (for queries: IN (...)).</summary>
        public static readonly string[] Waiting = [Task];

        public static bool Waits(string? stepType) => stepType == Task;

        /// <summary>Does this row wait for someone (with or without an action taken yet)?</summary>
        public static bool IsTask(string? stepType, Guid? openedByTransitionId) =>
            Waits(stepType) || (stepType == Start && openedByTransitionId is not null);

        /// <summary>An open task: a task row without an action. The one definition of it.</summary>
        public static bool IsOpenTask(WorkflowStep row, string? stepType) =>
            row.Workflowstepactionid is null && IsTask(stepType, row.Templateworkflowtransitionid);

        /// <summary>
        /// Has the process been at this row's step before (an earlier row of the same template step)?
        /// The first request at the start is not a revisit; the start reached again by a path is.
        /// Decides which actions are offered (TemplateWorkflowStepAction.ShownOn).
        /// Earlier: opened before it. The rows one call opens share its time, so the process's first start row - the only
        /// row no path opened - counts as earlier than every other: the start reached again in the call that started the
        /// process is a return too.
        /// </summary>
        public static bool IsRevisit(IEnumerable<WorkflowStep> rows, WorkflowStep row) =>
            rows.Any(r => r.Id != row.Id && r.Templateworkflowstepid == row.Templateworkflowstepid
                && (r.Createdat < row.Createdat || (r.Templateworkflowtransitionid is null && row.Templateworkflowtransitionid is not null)));

        /// <summary><see cref="IsOpenTask"/> for database queries (the row's template step is joined).</summary>
        public static readonly Expression<Func<WorkflowStep, bool>> OpenTask = s =>
            s.Workflowstepactionid == null
            && (Waiting.Contains(s.TemplateWorkflowStep!.Steptype)
                || (s.TemplateWorkflowStep!.Steptype == Start && s.Templateworkflowtransitionid != null));
    }

    /// <summary>
    /// What a step waits for besides a person (user decision 2026-10-12): the sub-processes its row started that still
    /// run - it takes no action until they have all finished (completed or cancelled). The one definition of it: the
    /// engine refuses the action with it, the task page says it beforehand.
    /// </summary>
    public static class SubProcessWait
    {
        /// <summary>The filter, for queries.</summary>
        public static Expression<Func<WorkflowInstance, bool>> RunningOf(Guid stepRow) =>
            i => i.Parentworkflowstepid == stepRow && i.Status == App.Domain.Enums.InstanceStatus.Running;

        /// <summary>For the user: the numbers of the processes it waits for.</summary>
        public static string Message(IReadOnlyList<long> numbers) =>
            numbers.Count == 1
                ? Text.Of("engine.waitsForSubProcessOne", new { numbers = string.Join(", No. ", numbers) })
                : Text.Of("engine.waitsForSubProcessMany", new { numbers = string.Join(", No. ", numbers) });

        /// <summary>
        /// The sub-processes as process code sees who acts (IFlowContext.Actor) when a step moves on by itself once they
        /// have all finished (TemplateWorkflowSteps.SubProcessesDoneActionId, 2026-11-15): named "Sub-processes", the one
        /// actor of that kind; nobody in the organization.
        /// </summary>
        public static App.Sdk.PersonInfo Person => new(Actor.SubProcessesId, "Sub-processes", string.Empty, null, null, null, null);
    }

    /// <summary>TemplateWorkflowFields.DataType values and the CLR types process code may use for them.</summary>
    public static class FieldDataTypes
    {
        public const string Text = "Text";
        public const string Number = "Number";
        public const string Decimal = "Decimal";
        public const string Date = "Date";
        /// <summary>
        /// A day and a time (user request 2026-11-28: hourly leave): a moment, stored in UTC as "yyyy-MM-ddTHH:mm:ssZ"; the
        /// pages take and show it in each person's own clock. A Date stays a day without a time.
        /// </summary>
        public const string DateTime = "DateTime";
        public const string Bool = "Bool";
        /// <summary>Repeated rows; its columns are fields too (ParentFieldId). Never a column itself.</summary>
        public const string Table = "Table";
        /// <summary>
        /// A record chosen from a table (App.Sdk.Reference): stored as { "id", "text" }. A grid's column too since 2026-12-04 (a
        /// Dropdown column: each row's cell is such a record, chosen from the column's [Lookup]).
        /// </summary>
        public const string Reference = "Reference";
        /// <summary>Uploaded files, one or several (App.Sdk.FileRef): stored as [{ "id", "name" }] (SDK 1.14).</summary>
        public const string Files = "Files";

        /// <summary>Every data type, in the order the designer offers them (the CHECK in AppDbContextSchema.cs).</summary>
        public static readonly string[] All = [Text, Number, Decimal, Date, DateTime, Bool, Table, Reference, Files];

        /// <summary>A field's C# type in the form class (nullable added by the caller); Table: its row list.</summary>
        public static string ClrType(string dataType) => dataType switch
        {
            Number => "long",
            Decimal => "decimal",
            Date => "DateTime",
            DateTime => "DateTime",
            Bool => "bool",
            Reference => "Reference",
            Files => "List<FileRef>",
            _ => "string"
        };

        /// <summary>What a table's column can be (a table is never nested; no files in a cell). Reference: a Dropdown column (2026-12-04).</summary>
        public static readonly string[] ColumnTypes = [Text, Number, Decimal, Date, DateTime, Bool, Reference];

        public static bool Accepts(string dataType, Type clrType)
        {
            var type = Nullable.GetUnderlyingType(clrType) ?? clrType;
            return dataType switch
            {
                Text => type == typeof(string),
                Number => type == typeof(long) || type == typeof(int),
                Decimal => type == typeof(decimal) || type == typeof(double),
                Date => type == typeof(System.DateTime) || type == typeof(DateOnly),
                DateTime => type == typeof(System.DateTime),
                Bool => type == typeof(bool),
                Table => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>) && type.GetGenericArguments()[0].IsClass,
                Reference => type == typeof(App.Sdk.Reference),
                Files => type == typeof(List<App.Sdk.FileRef>),
                _ => false
            };
        }
    }

    /// <summary>TemplateWorkflowStepFields.Mode values. No row = the field is hidden on that step.</summary>
    public static class FieldModes
    {
        public const string ReadOnly = "ReadOnly";
        public const string Editable = "Editable";
        public const string Required = "Required";

        /// <summary>Every mode, in the order the designer offers them (the CHECK in AppDbContextSchema.cs).</summary>
        public static readonly string[] All = [ReadOnly, Editable, Required];

        public static bool CanEdit(string mode) => mode is Editable or Required;

        /// <summary>
        /// How a step shows a field by default (user decision 2026-10-01), for a field added to the process
        /// and for the fields of a step added to it: the requester fills it at Start, the people acting
        /// later see it read-only. Every step has a page. Changed per step in the page designer (right click).
        /// </summary>
        public static string DefaultFor(string stepType) => stepType == WorkflowStepTypes.Start ? Editable : ReadOnly;
    }
}
