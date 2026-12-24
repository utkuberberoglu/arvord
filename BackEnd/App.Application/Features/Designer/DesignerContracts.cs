using App.Application.Texts;
using App.Application.Features.Assignments;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Features.Pages;
using App.Application.Features.Versions;
using App.Domain.Entities;
using FluentValidation;

namespace App.Application.Features.Designer
{
    // ---- What the designer screen gets --------------------------------------------------------

    public record DesignSummaryDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>OnDesign, Active or Passive.</summary>
        public string Status { get; set; } = string.Empty;
        /// <summary>The version chosen for new requests ("v2"; null: none yet).</summary>
        public string? CurrentVersion { get; set; }
        /// <summary>The newest saved version ("v3"; null: none): not the current one = saved, not used yet.</summary>
        public string? LatestVersion { get; set; }
        /// <summary>Why new requests cannot start although it is Active (its process code), or null.</summary>
        public string? Problem { get; set; }
        public int StepCount { get; set; }
        public int RunningCount { get; set; }
        /// <summary>Its menu group's name (null: directly under Processes).</summary>
        public string? Group { get; set; }
        public bool IsReport { get; set; }
        /// <summary>Started from the background (schedules, the API): not in the menu.</summary>
        public bool IsBackground { get; set; }
    }

    /// <summary>
    /// One process's whole design. Nodes and edges are the same DTOs the flow view draws (one
    /// renderer), filled with the designer's extra fields. Options are the assignment targets by Id.
    /// </summary>
    public record DesignDto
    {
        public Guid Id { get; set; }
        /// <summary>Whether it takes new requests, its versions, and changes not saved as a version.</summary>
        public ProcessStateDto State { get; set; } = new();
        /// <summary>
        /// The process's code files not running yet (changed after the running code was built; development
        /// machine only): the screen says so, a value or rule from them does nothing until they run.
        /// </summary>
        public List<string> PendingCode { get; set; } = new();
        /// <summary>Why the process's latest code does not compile ("File.cs(12): message"); the last working code runs.</summary>
        public List<string> CodeErrors { get; set; } = new();
        public string Name { get; set; } = string.Empty;
        /// <summary>A report: only its start step; no actions, paths or schedules are offered.</summary>
        public bool IsReport { get; set; }
        public int RunningCount { get; set; }
        public List<FlowNodeDto> Nodes { get; set; } = new();
        public List<FlowEdgeDto> Edges { get; set; } = new();
        /// <summary>Errors block saving a version; warnings do not.</summary>
        public List<DesignProblemDto> Problems { get; set; } = new();
        /// <summary>Condition files can be written here (Development only, README decision 4).</summary>
        public bool CanWriteConditions { get; set; }
        /// <summary>Editors a condition file can be opened in on this machine ("VS Code", "Visual Studio"); empty elsewhere.</summary>
        public List<string> Editors { get; set; } = new();
        /// <summary>Everything a step can be assigned to (active only), labelled; the screen searches it.</summary>
        public List<FlowAssigneeDto> Targets { get; set; } = new();
        /// <summary>The people who may start the process today (a scheduled start runs on behalf of one of them).</summary>
        public List<PersonOptionDto> Starters { get; set; } = new();
        /// <summary>The processes a task step can start as a sub-process (every process but the reports; this one too).</summary>
        public List<ProcessOptionDto> Processes { get; set; } = new();
    }

    public record ProcessOptionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public record PersonOptionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Detail { get; set; }
    }

    public record DesignProblemDto
    {
        public string Message { get; set; } = string.Empty;
        public bool IsWarning { get; set; }
        public Guid? StepId { get; set; }
        public Guid? TransitionId { get; set; }
    }

    public record ConditionFileDto
    {
        /// <summary>Full path of the written file (for "Open in VS Code").</summary>
        public string Path { get; set; } = string.Empty;
        public DesignDto Design { get; set; } = new();
    }

    // ---- Requests (strings nullable so the validators own "required") ----------------------

    /// <summary>
    /// IsReport: made as a report (one step, opened, never started); IsBackground: started from the background, not in the
    /// menu. Only when it is made; both: a report opened only from a row button.
    /// </summary>
    public record SaveProcessRequest(string? Name, bool IsReport = false, bool IsBackground = false);

    /// <summary>
    /// A scheduled start on the start step: Repeat (Once, Daily, Weekly, Monthly) from StartsAt (a moment, the first
    /// run), on behalf of a person who may start the process, taking a start action (may be left out when it has one).
    /// </summary>
    /// <summary>OnNonWorkingDay: a run on a day that is not a working day - Run (default), NextWorkday or Skip.</summary>
    public record AddScheduleRequest(string? Repeat, DateTime StartsAt, Guid OnBehalfOfUserId, Guid? ActionId, string? OnNonWorkingDay = null);

    /// <summary>A sub-process on a task step: the process the step starts when a request arrives at it, and waits for.</summary>
    public record AddSubProcessRequest(Guid ProcessId);

    /// <summary>The started process's start action (2026-11-15): one of its start step's actions; null - its start's one action.</summary>
    public record SetSubProcessStartRequest(Guid? ActionId);

    /// <summary>The action a step takes by itself once its sub-processes have all finished (2026-11-15); null - a person acts.</summary>
    public record SetSubProcessesDoneRequest(Guid? ActionId);

    /// <summary>
    /// Assignees replaces the step's targets (empty or null: not assigned). Watchers replaces its watchers (empty: none;
    /// null: left as they are). TimerMinutes + TimerActionId: the step's timer (both or neither; the action is one of
    /// the step's own). TimerCounts: what the timer counts - Clock or WorkingTime (the business calendar); null: left as
    /// it is (a step without a timer counts the clock).
    /// </summary>
    public record SaveStepRequest(string? Name, List<AssigneeRequest>? Assignees, int? TimerMinutes = null, Guid? TimerActionId = null,
        List<AssigneeRequest>? Watchers = null, string? TimerCounts = null);

    /// <summary>The visibility flags left null keep their value (a rename alone does not touch them).</summary>
    public record SaveActionRequest(string? Name, bool? HideOnFirstVisit = null, bool? HideOnRevisit = null);

    /// <summary>
    /// A path from an action: to an existing step (ToStepId), or to a new step (NewStepName +
    /// NewStepType: Task, the default and the only one). The new step may be assigned at once (optional;
    /// same rule as SaveStepRequest). There are no end steps: an action without a path ends its branch.
    /// </summary>
    public record AddPathRequest(
        Guid? ToStepId,
        string? NewStepName,
        string? NewStepType,
        List<AssigneeRequest>? Assignees = null);

    public class SaveProcessRequestValidator : AbstractValidator<SaveProcessRequest>
    {
        public SaveProcessRequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage(_ => Text.Of("designer.processNameRequired"))
                .MaximumLength(200).WithMessage(_ => Text.Of("designer.processNameTooLong"));
        }
    }

    public class SaveStepRequestValidator : AbstractValidator<SaveStepRequest>
    {
        public SaveStepRequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage(_ => Text.Of("designer.stepNameRequired"))
                .MaximumLength(200).WithMessage(_ => Text.Of("designer.stepNameTooLong"));
            RuleFor(x => x.TimerMinutes).GreaterThan(0).When(x => x.TimerMinutes is not null)
                .WithMessage(_ => Text.Of("designer.timerAtLeastMinute"));
            RuleFor(x => x).Must(x => (x.TimerMinutes is null) == (x.TimerActionId is null))
                .WithMessage(_ => Text.Of("designer.timerNeedsBoth"));
            RuleFor(x => x.TimerCounts).Must(c => Enum.TryParse<App.Domain.Enums.TimerCounts>(c, out var counts) && c == counts.ToString())
                .When(x => x.TimerCounts is not null)
                .WithMessage(_ => Text.Of("designer.timerCounts"));
        }
    }

    public class SaveActionRequestValidator : AbstractValidator<SaveActionRequest>
    {
        public SaveActionRequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage(_ => Text.Of("designer.actionNameRequired"))
                .MaximumLength(100).WithMessage(_ => Text.Of("designer.actionNameTooLong"));
        }
    }

    /// <summary>Where an existing path leads from now on.</summary>
    public record MovePathRequest(Guid? ToStepId);

    public class AddPathRequestValidator : AbstractValidator<AddPathRequest>
    {
        public AddPathRequestValidator()
        {
            RuleFor(x => x.NewStepName).NotEmpty().When(x => x.ToStepId is null)
                .WithMessage(_ => Text.Of("designer.nameNewStep"))
                .MaximumLength(200).WithMessage(_ => Text.Of("designer.stepNameTooLong"));
        }
    }

    // ---- Condition files (process code) ------------------------------------------------------

    /// <summary>
    /// Writes into the process-code project (App.Processes): path-condition skeletons and the
    /// fields of the form data class. File IO is infrastructure, so the implementation lives
    /// in WebApp.API and exists only in Development (README decision 4); elsewhere
    /// <see cref="NoProcessCode"/> is registered and the designer cannot write code.
    /// </summary>
    public interface IProcessCodeWriter
    {
        bool Enabled { get; }

        /// <summary>The file already written for this path, if any.</summary>
        string? FindFile(Guid transitionId);

        /// <summary>
        /// Writes the path's condition file (and the process's own files the first time); never overwrites. A condition only decides
        /// whether the path is followed: its skeleton names the action's own code as the place for what the action does.
        /// </summary>
        ConditionFileResult Write(TemplateWorkflow design, TemplateWorkflowTransition path);

        /// <summary>
        /// Whether the path's condition file (FindFile's) is still a skeleton the designer wrote for it - in any shape it ever wrote -
        /// and holds nothing else: "Remove condition" may delete it.
        /// </summary>
        bool IsUntouchedCondition(string file, Guid transitionId);

        /// <summary>
        /// Deletes the path's condition file while it is untouched (IsUntouchedCondition) - only that file; the path is followed
        /// every time once the code compiles again. Null when deleted; otherwise why not (no file, or one changed by hand).
        /// </summary>
        string? RemoveCondition(Guid transitionId);

        /// <summary>The step's enter (exit: false) or exit code file, if written.</summary>
        string? FindStepCode(Guid stepId, bool exit);

        /// <summary>Writes the step's enter or exit code skeleton (Steps/On&lt;Step&gt;Enter|Exit.cs) once; an existing one is returned.</summary>
        ConditionFileResult WriteStepCode(TemplateWorkflow design, TemplateWorkflowStep step, bool exit);

        /// <summary>
        /// What the steps' Post-work writes into this process's rows of its tables (owner's decision 2026-12-01), read from the
        /// code as it is now: in each [StepExit] method in the process's folder, each table's block (DataCode.PostWorkBlock - from
        /// the line that opens the row down to the table's "// bpm:fields &lt;Table&gt;" line) and in it each line as the designer
        /// writes it - a field's (DataCode.BindingOf) or a ready value's (DataCode.ValueOf). A line changed by hand is the
        /// developer's and is not listed.
        /// </summary>
        IReadOnlyList<PostWorkWrite> PostWorkWrites(TemplateWorkflow design);

        /// <summary>
        /// Changes the steps' Post-work for this process's rows of its tables: each change adds a field's line to a step's block
        /// for a table - the block, and the step's Post-work file (Steps/On&lt;Step&gt;Exit.cs, the skeleton WriteStepCode writes),
        /// written the first time; an existing Post-work without the block gets it before its closing
        /// "return StepResult.Continue();" - or takes the field's lines out of the block while they are as the designer wrote them
        /// (a block left as written with no line goes whole). Every change is worked out before a file is written: one the writer
        /// cannot make safely (code that does not parse, a Post-work that returns before its end...) refuses them all, nothing
        /// written, its sentence giving the lines to add by hand. Never a second [StepExit] for a step; the rest of a file is kept
        /// as it is (its line ends, its byte order mark). A new block saves the way the table's record file (Saves/&lt;Table&gt;Record.cs)
        /// does - its first shape's Save answers a sentence (DataCode.SavesASentence) - so the two always compile together.
        /// One row per press (owner's decision 2026-12-02): a step whose Post-work saves the row after the change - its actions' own
        /// code leaves the save to it, the save line the designer wrote there becoming the line that says so (FlowCode.SavedByPostWork,
        /// the record file brought to share the row first); and a block an action of the step opens the row for stays when its last
        /// field's line goes, so what the action sets is still saved.
        /// </summary>
        PostWorkResult WritePostWork(TemplateWorkflow design, IReadOnlyList<PostWorkChange> changes);

        /// <summary>
        /// Writes Saves/&lt;Table&gt;Record.cs - this process's row of the table, its Open and Save (content: DataCode.Record) - when
        /// the process has none (one that is there is answered as it is, never overwritten), and fits the table's blocks in the
        /// steps' Post-work to it: a block still saving the first way (its record file was deleted; StepCode.Upgrade), as the
        /// designer wrote it, gets the present save line, so no block and record file are left that do not compile together.
        /// </summary>
        ConditionFileResult WriteRecord(TemplateWorkflow design, string table, Func<ProcessClassNames, string> content);

        /// <summary>
        /// Gives Save in the table's record file (Saves/&lt;Table&gt;Record.cs) the new-row check of a required column that is
        /// written now (owner's rule 2026-12-01: a required column bound later gets its check): the line - check, given the name
        /// Save gives the row and whether the file is of the first shape (DataCode.SavesASentence; DataCode.RequiredCheck) - goes
        /// on its own line above Save's "rows.Add(row);", when Save names the column nowhere yet; the present shape (StepResult?
        /// Save) and the first (string? Save) both. The rest of the file stays as it is (its line ends, its byte order mark).
        /// Added: false when Save had it (or there is no record file). Error, nothing written: what it cannot do safely, with the
        /// line to add by hand.
        /// </summary>
        RecordCheckResult AddRecordCheck(TemplateWorkflow design, string table, string column, Func<string, bool, string> check);

        /// <summary>
        /// Brings the table's record file of an earlier shape (Saves/&lt;Table&gt;Record.cs whose Save answers the sentence,
        /// DataCode.SavesASentence, or whose Open reads the row on every call - before 2026-12-02, DataCode.SharesTheRow) and the
        /// code using it in the process's folder to the present shape in one write, nothing deleted and nothing left that does not
        /// compile (owner's requests 2026-12-02): the record file changed in place (RecordCode.Upgrade, RecordCode.Share), the
        /// table's blocks in the steps' Post-work as the designer wrote them get the present save line (StepCode.Upgrade), and an
        /// action's own code on a step whose Post-work saves the row leaves the save to it (its save line as the designer wrote
        /// it becomes the line that says so, FlowCode.SavedByPostWork; a save changed by hand stays and keeps working). A use of
        /// Save it did not write in a way that would not compile then ("is string", a sentence kept in a variable...), or an Open
        /// it cannot change safely, changes nothing at all: Error says why, and the code keeps working as it is. Done: false when
        /// there was nothing to bring (no record file, or one of the present shape).
        /// </summary>
        RecordUpgradeResult UpgradeRecord(TemplateWorkflow design, string table);

        /// <summary>
        /// The table each record-picking field of the process picks from, by its [Lookup] code as written: the one table its
        /// method reads (the T of its Query&lt;T&gt;() calls, by the name the Data panel gives it) - field Id → table name. A
        /// field whose code reads no table or several, or has no such code, is not in it.
        /// </summary>
        IReadOnlyDictionary<Guid, string> LookupTables(TemplateWorkflow design);

        /// <summary>
        /// The person pieces of the process (the page designer's Started by / Acting person, owner's request 2026-12-02), by their
        /// code as written: a field whose [FieldDefault] answers "new Reference(person.Id, person.Name)" with person who started
        /// (Initiator) or the person found for who acts (Actor) - field Id → DataCatalog.People.Initiator / Actor. A field with a
        /// [Lookup] is a Dropdown, not a piece (a Dropdown of people reads who started the same way), and is not in it.
        /// </summary>
        IReadOnlyDictionary<Guid, string> PersonFields(TemplateWorkflow design);

        /// <summary>The file of a sub-process's start forms ([SubProcess], by the relation's Id), if written.</summary>
        string? FindSubProcessCode(Guid relationId);

        /// <summary>
        /// Writes that code's skeleton (SubProcesses/Start&lt;Process&gt;On&lt;Step&gt;.cs) once; an existing one is returned.
        /// childForm: the started process's form class, with its namespace.
        /// </summary>
        ConditionFileResult WriteSubProcessCode(TemplateWorkflow design, TemplateWorkflowStep step, Guid relationId, string childName, string childForm);

        /// <summary>
        /// Writes the process's active fields ([Field] properties; a table's list and row class) into
        /// &lt;Process&gt;FormData.cs, the form class's one file (2026-12-01): only the block between its
        /// "// bpm:form-fields begin" and "end" lines is rewritten (added the first time), everything else in
        /// the file is the developer's and stays as it is; a deleted field leaves the block. An old
        /// &lt;Process&gt;FormData.g.cs part is merged into the file this way and deleted. Null when written,
        /// otherwise why not (then nothing was written). A grid whose row class has [RowId] keeps it (SDK 1.18), and rowIdFor - a
        /// grid's code, when its rows are written to a table - gets it (FormCode.RowIdMember).
        /// </summary>
        string? WriteFormData(TemplateWorkflow design, string? rowIdFor = null);

        /// <summary>
        /// Writes Saves/&lt;Table&gt;Rows.cs - this process's rows of the table written from a grid, its Open, Save and RemoveGone
        /// (content: DataCode.Rows; SDK 1.18) - when the process has none; one that is there is answered as it is, never overwritten.
        /// </summary>
        ConditionFileResult WriteRows(TemplateWorkflow design, string table, Func<ProcessClassNames, string> content);

        /// <summary>
        /// AddRecordCheck for a rows file (Saves/&lt;Table&gt;Rows.cs): check - given the names Save gives the row and the grid row's
        /// number - above Save's "rows.Add(row);", when Save names the column nowhere yet.
        /// </summary>
        RecordCheckResult AddRowsCheck(TemplateWorkflow design, string table, string column, Func<string, string, string> check);

        /// <summary>
        /// Writes a page's page.html (step null: the default page) into its folder under the process's
        /// Pages/: the existing folder, or a new one (Default, or named after the step) with its
        /// page.config.json. Path is the page.html file.
        /// </summary>
        ConditionFileResult WritePage(TemplateWorkflow design, Guid? stepId, string? stepName, string html, string? css = null);

        /// <summary>
        /// The path of one of the page's files (page.html, page.css or page.js), written first as a
        /// starting skeleton when it does not exist - so "Open CSS" always has a file to open.
        /// </summary>
        ConditionFileResult EnsurePageFile(TemplateWorkflow design, Guid? stepId, string? stepName, string file, string fallbackHtml);

        /// <summary>Removes a step's own page folder (the step falls back to the default page).</summary>
        string? DeletePage(TemplateWorkflow design, Guid stepId);

        /// <summary>
        /// The process's code as written: its form and process classes and every [Command]
        /// in its folder (empty when the process has no code yet).
        /// </summary>
        IReadOnlyList<ProcessCodeFile> CodeFiles(TemplateWorkflow design);

        /// <summary>The form or process class file (kind FormData / Process), written first when the process has no code yet.</summary>
        ConditionFileResult EnsureProcessFile(TemplateWorkflow design, string kind);

        /// <summary>
        /// Writes folder/name.cs of the process from content; when it already exists, adds line above the
        /// line holding marker instead (the designer's "add one more" into code it wrote - the developer may
        /// remove the marker to stop that), with the marker's indentation; a line holding "\n" is several lines.
        /// Error: the marker is gone.
        /// </summary>
        ConditionFileResult WriteOrExtend(TemplateWorkflow design, string folder, string name, Func<ProcessClassNames, string> content, string marker, string line);

        /// <summary>The action's [Action] code file (the first file binding the action's Id), if written.</summary>
        string? FindActionCode(Guid actionId);

        /// <summary>
        /// Writes the action's [Action] code skeleton (Saves/On&lt;Step&gt;&lt;Action&gt;.cs, the Flow designer's action tab and
        /// panel) once; an existing file binding the action is returned instead. When the process has a record file
        /// (Saves/&lt;Table&gt;Record.cs, either shape; with several the first by name) the skeleton opens that row and leaves a line
        /// for the developer under a hint; where the step's Post-work saves the row (its block for the table) the action leaves the
        /// save to it - one row per press, saved once at the end (owner's decision 2026-12-02; a record file written before is
        /// first brought to share the row, or nothing is written: Error) -, else it saves the row, its refusal refusing the action.
        /// </summary>
        ConditionFileResult WriteActionCode(TemplateWorkflow design, TemplateWorkflowStep step, TemplateWorkflowStepAction action);

        /// <summary>
        /// The C# files of the process's Saves/ folder as they are now (none when the process has no code yet): each with its
        /// name (no extension), full path, path as shown (from the process-code root) and lines.
        /// </summary>
        IReadOnlyList<SaveFileText> SaveFiles(TemplateWorkflow design);

        /// <summary>
        /// Removes from one file of the process's code every line whose text (trimmed) is one of lines; the rest of the file
        /// stays as it is. Returns how many lines went (0: nothing changed, the file is not written).
        /// </summary>
        int RemoveLines(string path, IReadOnlyCollection<string> lines);

        /// <summary>
        /// Writes a new code file of the process (in folder under the process's own, e.g. Fields/): the
        /// text comes from content, given the process's class names. Never overwrites (a taken name gets a
        /// number); the file is the developer's afterwards. Path is the file.
        /// </summary>
        ConditionFileResult WriteProcessFile(TemplateWorkflow design, string folder, string name, Func<ProcessClassNames, string> content);

        /// <summary>
        /// The code side of the Data panel's "Edit table…" (2026-12-02), worked out on the texts first and written only when write
        /// is true and nothing refused: the [DataModel] class in its own file (ModelCode: properties renamed - with the nameof()
        /// and names in the class's attributes -, changed, removed, added above its closing brace; the rest of the file, its line
        /// ends and byte order mark kept), the designer's lines given (each still as Was, else nothing is written), and the
        /// migration's files (Migrations/NNNN_name.&lt;engine&gt;.sql, the next number, after the class). Uses: the other lines
        /// of the process code that name a property of UsesOf ("file:line", found by the C# compiler's binding, and the
        /// conditions of Set&lt;Model&gt;().Where) - not the lines given, nor the ones Handled. Error: the class is not in the
        /// process's folder, or cannot be changed safely (nothing written).
        /// </summary>
        TableCodeResult EditTableCode(TemplateWorkflow design, TableCodeEdit edit, bool write);

        /// <summary>
        /// Deletes the generated code of a deleted field: the files whose only bindings are the field's [Lookup] /
        /// [FieldDefault] (a file that also binds anything else is kept), and - code given: a top-level field's - the line a
        /// Dropdown's choices fill it with (Fields/: ".Fill(f => f.&lt;Code&gt;, r.&lt;Column&gt;)", DataCode.WithoutFill) while it
        /// is as the designer wrote it. Returns the files deleted or changed, relative to the process folder.
        /// </summary>
        IReadOnlyList<string> DeleteFieldCode(TemplateWorkflow design, Guid fieldId, string? code);

        /// <summary>
        /// Takes a deleted top-level field off every page of the process (the shared one and each step's own, in this writer's
        /// folder): its &lt;bpm-field&gt; elements from page.html and their rules from the designer's block of page.css
        /// (PageHtml.WithoutField, PageCss.WithoutRules) - what the page designer wrote for it; the author's CSS and page.js are
        /// never changed. Returns the files changed (shown from the process-code root).
        /// </summary>
        IReadOnlyList<string> DeleteFieldFromPages(TemplateWorkflow design, string code);

        /// <summary>
        /// Where a field shows up in the process's files: its choices ([Lookup]) and read-only value
        /// ([FieldDefault]), its form property (&lt;Process&gt;FormData.cs), each line of a step's Post-work that writes it into
        /// this process's row ("Write", PostWorkWrites), the first other line of each code file that names its form property
        /// (Form.&lt;Code&gt; or form.&lt;Code&gt;: "Write" in Saves/, "Code" elsewhere), a [RowAction] / [StartButton] whose Fill
        /// names it ("Code": a button of any process starting this one, or one of this process's filled from it), and on the
        /// process's pages - the page folder given first (its page.html, page.css and page.js listed whenever they exist), then
        /// each other page where it shows up - its page.html element ("Page"), its element's rule in the designer's block of
        /// page.css ("Style"), the first page.js line holding its code as a string ("Script") and the first page.css line outside
        /// that block naming it ("Code": the author's) - each a file and, when found, a line (1-based).
        /// </summary>
        IReadOnlyList<CodeLocation> FieldLocations(TemplateWorkflow design, Guid fieldId, string code, string? pageFolder);

        /// <summary>The path is an existing file of the process code (only those are opened on request).</summary>
        bool IsProcessFile(string path);

        /// <summary>
        /// The other processes whose code names a process's table classes (2026-12-06: a process uses another process's tables): for
        /// each of tables - classes of the namespace space, the owner's - the processes (their [Process] Ids) with a file in their
        /// folder naming it as a type: by its full name (from global:: too) or a part of it ending in the class, or by the bare
        /// name in a file with "using space;" (ModelUses.Named: a comment, a string or a member of that name never counts). The
        /// owner's own folder is not read.
        /// </summary>
        IReadOnlyDictionary<string, IReadOnlyList<Guid>> TableUsers(Guid owner, string space, IReadOnlyCollection<string> tables);

        /// <summary>The text of a file of the process code (null: none such).</summary>
        string? ReadProcessFile(string path);

        /// <summary>Writes now over a file of the process code while its text is still was (its byte order mark kept); false: changed since, nothing written.</summary>
        bool ReplaceProcessFile(string path, string was, string now);

        /// <summary>
        /// The buttons that start another process in the process's code as written now (2026-12-05): each [Command] method of the
        /// process's folder - its name, the one table its query reads, the property of its rows holding a record (a Reference) and its
        /// [RowAction]s - and the process class's [StartButton]s, each with its line.
        /// </summary>
        ProcessButtons Buttons(TemplateWorkflow design);

        /// <summary>
        /// "Add a row button…" (2026-12-05): attribute (DataCode.RowAction) goes on the list's command, under its attributes; the command
        /// is marked ReadOnly = true when it says nothing of it and its query only reads, as the designer writes a list's; record - the
        /// rows' property the button fills a Dropdown with, given the query's row (DataCode.RowRecord) - is added to its rows, only while
        /// the query is as the designer writes it. Worked out on the file's text and written once, only when the code would compile then.
        /// Null when written; otherwise why not (nothing written), with the line to add by hand.
        /// </summary>
        string? AddRowButton(TemplateWorkflow design, string command, string attribute, Func<string, string>? record);

        /// <summary>"Add a start button…" (2026-12-05): attribute (DataCode.StartButton) goes on the process class, under its attributes - as AddRowButton.</summary>
        string? AddStartButton(TemplateWorkflow design, string attribute);

        /// <summary>
        /// Takes the button with this label out - of the command's (a row button) or, command null, of the process class (a start
        /// button) - while its line is as the designer writes it (DataCode.RowAction / StartButton). Null when taken out; otherwise
        /// why not, naming its line.
        /// </summary>
        string? RemoveButton(TemplateWorkflow design, string? command, string label);

        /// <summary>
        /// The process class's namespace, name and form class as its files have them (FileName empty), so a button can name a process
        /// whose code was just written and does not run yet (2026-12-06, "Add New / Edit / Delete…"); null: no code yet.
        /// </summary>
        ProcessClassNames? NamesOf(TemplateWorkflow design);

        /// <summary>
        /// A list's command read back for "Edit list…" (2026-12-06) while its query is as the designer writes a list's (DataCode.List;
        /// the caller compares its body with DataCode.ListBody). List null: the process's folder has no such command (Problem null) or
        /// its query was changed by hand (Problem says so, naming its line).
        /// </summary>
        (ListQuery? List, string? Problem) ListOf(TemplateWorkflow design, string command);

        /// <summary>
        /// Writes body (DataCode.ListBody) over the list's method body while it is still list.Block, indented as the method and with
        /// the file's line ends; only when the code would compile then. Null when written; otherwise why not (nothing written).
        /// </summary>
        string? ReplaceList(ListQuery list, string body);
    }

    /// <summary>
    /// A list's command as written (IProcessCodeWriter.ListOf): its name as the [Command] says it, its file and line, the one table its
    /// query reads (the class's last name), the rows' columns (r.X, the Id too), the order and the filter (FilterBy: Initiator, Actor
    /// or a Dropdown's code), whether it leaves out the rows removed from use (.Where(r => !r.IsDeleted)), its related columns
    /// (DataCode.RelatedMember: the rows' name, the table's last name, the Id column, the column read), the rows' other members as
    /// written (a row button's record), the row buttons' fills from the row (button label, row property), and the method's body as written.
    /// </summary>
    public sealed record ListQuery(string Command, string Path, string Shown, int Line, string Table, IReadOnlyList<string> Columns, string? OrderBy,
        bool Descending, string? FilterColumn, string? FilterBy, bool HidesRemoved, IReadOnlyList<(string Name, string Table, string Column, string Shows)> Related,
        IReadOnlyList<string> Extras, IReadOnlyList<(string Button, string From)> Filled, string Block);

    /// <summary>
    /// The buttons in a process's code (IProcessCodeWriter.Buttons): its commands with their row buttons, and the process class's
    /// namespace and start buttons (none: no code yet).
    /// </summary>
    public sealed record ProcessButtons(IReadOnlyList<CommandButtons> Commands, string? Namespace, IReadOnlyList<ButtonLine> StartButtons);

    /// <summary>
    /// A [Command] method: its name, its namespace, the one table its query reads (Query&lt;T&gt;; null: none or several), the property of
    /// its rows that holds a record (name = new Reference(...); null: none) and its [RowAction]s.
    /// </summary>
    public sealed record CommandButtons(string Name, string Namespace, string? Table, string? Record, IReadOnlyList<ButtonLine> Buttons);

    /// <summary>A [RowAction] / [StartButton] as written: its label, its typeof(...) as written, its file (full, as shown) and line (1-based).</summary>
    public sealed record ButtonLine(string Label, string Target, string Path, string Shown, int Line);

    /// <summary>
    /// A place in the process's files. Kind: Choices, Value, Form property, Write (a Saves/ line naming it), Code (another
    /// code line naming it: C#, a button's Fill, an author's page.css rule), Page, Script (a page.js line) or Style (its rule).
    /// </summary>
    public sealed record CodeLocation(string Kind, string Path, string File, int? Line)
    {
        /// <summary>
        /// A line someone's code has that names the field (Write, Code, Script): once the designer took out what it wrote for a
        /// deleted field, what is left of these is the developer's to change (PageDesignDto.CodeToFix).
        /// </summary>
        public bool NamesTheField => Kind is "Write" or "Code" or "Script";
    }

    /// <summary>A file of the process's Saves/ folder: its name without ".cs", full path, path as shown, and its lines.</summary>
    public sealed record SaveFileText(string Name, string Path, string Shown, IReadOnlyList<string> Lines);

    /// <summary>
    /// What "Edit table…" changes in the code (IProcessCodeWriter.EditTableCode): the class Model's properties (Properties),
    /// the property lines added (Added: name and line, TableCode.Property), the designer's lines (Lines), the properties whose
    /// other uses are listed (UsesOf: the names they have now), the places changed elsewhere that are no use left (Handled: a
    /// step's Post-work line taken out with WritePostWork; full path, 1-based line) and the migration (MigrationName and a
    /// text per database, DatabaseEngine.Names; none: no file).
    /// </summary>
    public sealed record TableCodeEdit(
        string Model,
        IReadOnlyList<ModelPropertyEdit> Properties,
        IReadOnlyList<(string Name, string Line)> Added,
        IReadOnlyList<LineEdit> Lines,
        IReadOnlyList<string> UsesOf,
        IReadOnlyList<(string Path, int Line)> Handled,
        string? MigrationName,
        IReadOnlyDictionary<string, string> Migration);

    /// <summary>
    /// One property of a [DataModel] class as "Edit table…" changes it (ModelCode.Edit): Remove - it goes, with the comment above
    /// it; else NewName (with the nameof() and names in the class's attributes), ElementType - its C# type without "?" (null: as
    /// it is) -, Nullable - whether its type has "?" (null: as it is; true also drops [Required], false gives a string = ""),
    /// SetsLength + Length - its [MaxLength] (null: none) - and SetsReferences + References - its [References(typeof(...))]
    /// type (null: none).
    /// </summary>
    public sealed record ModelPropertyEdit(string Name, string? NewName = null, bool Remove = false, string? ElementType = null, bool? Nullable = null,
        bool SetsLength = false, int? Length = null, bool SetsReferences = false, string? References = null);

    /// <summary>A line of the process code the designer wrote, changed (Now) or taken out (Now null) while it is still Was (trimmed); Line 1-based.</summary>
    public sealed record LineEdit(string Path, int Line, string Was, string? Now);

    /// <summary>
    /// What EditTableCode did or would do: Error - why nothing is written; Uses - the other lines that use what changes
    /// ("file:line", shown from the process-code root); Written - the files written (shown), the class first.
    /// </summary>
    public sealed record TableCodeResult(string? Error, IReadOnlyList<string> Uses, IReadOnlyList<string> Written);

    /// <summary>
    /// A line of a step's Post-work that writes into a column of this process's row of a table (IProcessCodeWriter.PostWorkWrites):
    /// the step (TemplateWorkflowSteps.Id), the table, the column, what it writes - a field (Field: its code) or a ready value
    /// (Value: ReadyValues; Field null) -, the file (full path, as shown), the line (1-based) and its text (trimmed; "Edit table…"
    /// changes it when the column is renamed or changed). A grid's rows (SDK 1.18): the grid itself on the table's Id (Field: the
    /// grid's code, Column "Id", the line that opens the table row), each of its columns' lines Field "&lt;Grid&gt;.&lt;Column&gt;"
    /// (DataCode.GridColumn) - never a top-level field's code.
    /// </summary>
    public sealed record PostWorkWrite(Guid StepId, string Table, string Column, string? Field, string Path, string Shown, int Line, string? Value = null,
        string? Text = null, string? OpenedBy = null);
    // OpenedBy (2026-12-05): the block opens the record chosen in this Dropdown (its code, from the open line's
    // "request.Form.<Dropdown>"), DataCode.OpenedBy; null: this process's row (or a grid's rows).

    /// <summary>
    /// A change of one step's Post-work (IProcessCodeWriter.WritePostWork) for one table of this process's row. Lines: given the
    /// row's name in the step's block, the lines to add (DataCode.PostWorkLine, DataCode.ValueLine); null: the lines of Field
    /// (its code) - or, with Value, of that ready value (Field null) - go: those writing Column, or every column when it is null.
    /// </summary>
    public sealed record PostWorkChange(TemplateWorkflowStep Step, string Table, string? Field, Func<string, IReadOnlyList<string>>? Lines,
        string? Column = null, string? Value = null, PostWorkGrid? Grid = null, PageDesigner.OpenedBy? Opened = null)
    {
        // Opened (2026-12-05): a new block opens the record chosen in that Dropdown (DataCode.PostWorkBlock), not this process's row.
        /// <summary>Whether the change adds lines (a field's, a ready value's, or a grid's columns') - else it takes lines out.</summary>
        public bool Adds => Lines is not null || Grid?.Lines is not null;
    }

    /// <summary>
    /// A grid whose rows a change of a step's Post-work writes to the table (SDK 1.18; DataCode.RowsBlock): its code (the form
    /// property the loop goes over) and label (the loop's comment), and - to add - its columns' lines given the table row's name
    /// and the grid row's (DataCode.RowsLine); null: the change takes lines out (Field: the grid - every line and the loop - or
    /// one column, "&lt;Grid&gt;.&lt;Column&gt;").
    /// </summary>
    public sealed record PostWorkGrid(string Code, string Label, Func<string, string, IReadOnlyList<string>>? Lines = null);

    /// <summary>What AddRecordCheck did: Added - the check line went into Save; Error - why nothing was written (with the line to add by hand).</summary>
    public sealed record RecordCheckResult(bool Added, string? Error);

    /// <summary>What UpgradeRecord did: Done - the record file and its uses were brought to the present shape; Error - why nothing was changed (the lines to change).</summary>
    public sealed record RecordUpgradeResult(bool Done, string? Error);

    /// <summary>
    /// What WritePostWork did: Error - why nothing was written (with the lines to add by hand); Left - the lines of the blocks a
    /// field was taken out of that still name it ("file:line"), changed by hand and so left for the developer.
    /// </summary>
    public sealed record PostWorkResult(string? Error, IReadOnlyList<string> Left);

    /// <summary>
    /// The names generated code needs: the process's namespace, its class and its form class, and the
    /// file's own name (unique in its folder, so methods named after it never clash in the class).
    /// </summary>
    public sealed record ProcessClassNames(string Namespace, string ClassName, string FormName, string FileName);

    public sealed record ConditionFileResult(string? Path, string? Error);

    /// <summary>One piece of a process's code on disk (see <see cref="ProcessCodeKinds"/>).</summary>
    public sealed record ProcessCodeFile(string Kind, string Name, string Path);

    /// <summary>
    /// The pieces of a process's code (the standard, one place): each kind is one attribute tied to a
    /// GUID, one folder (<see cref="ProcessCodeFolders"/>) and a method name that says what it does
    /// (<see cref="ProcessCodeNames"/>). The writer, the catalog's checks and the designer read them here.
    /// </summary>
    public static class ProcessCodeKinds
    {
        /// <summary>A step's [StepEnter] (on arriving); Name is the step's GUID.</summary>
        public const string StepEnter = "StepEnter";
        /// <summary>A step's [StepExit] (on leaving, whatever the action); Name is the step's GUID.</summary>
        public const string StepExit = "StepExit";
        /// <summary>A sub-process's [SubProcess] (its start forms); Name is the relation's GUID.</summary>
        public const string SubProcess = "SubProcess";
        public const string FormData = "FormData";
        public const string Process = "Process";
        public const string Command = "Command";
        /// <summary>A field's [Lookup] (its choices); Name is the field's GUID.</summary>
        public const string Lookup = "Lookup";
        /// <summary>A field's [FieldDefault] (its read-only value); Name is the field's GUID.</summary>
        public const string FieldDefault = "FieldDefault";
        /// <summary>A process table: a [DataModel] class (SDK 1.7); Name is the class name.</summary>
        public const string Table = "Table";
    }

    /// <summary>Where each kind of process code lives under the process's folder (App.Processes/&lt;Process&gt;/).</summary>
    public static class ProcessCodeFolders
    {
        /// <summary>Path conditions ([Transition]).</summary>
        public const string Paths = "Paths";
        /// <summary>Step enter / exit code ([StepEnter], [StepExit]).</summary>
        public const string Steps = "Steps";
        /// <summary>The start forms of the sub-processes a step starts ([SubProcess]).</summary>
        public const string SubProcesses = "SubProcesses";
        /// <summary>A field's value and choices ([FieldDefault], [Lookup]).</summary>
        public const string Fields = "Fields";
        /// <summary>
        /// Writing fields into a table - this process's row (&lt;Table&gt;Record.cs: its Open and Save, called from the steps'
        /// Post-work) or a row on one action ([Action]) - and an action's own code ([Action]).
        /// </summary>
        public const string Saves = "Saves";
        /// <summary>Named commands of the pages ([Command]).</summary>
        public const string Commands = "Commands";
        /// <summary>The process's tables ([DataModel]).</summary>
        public const string Models = "Models";
    }

    /// <summary>
    /// Method names that say what the code does, made once when the file is written (the GUID binds it,
    /// the name is for people): GoToHrApprovalAfterManagerApprove, OnManagerApprovalEnter, OnManagerApprovalExit.
    /// </summary>
    public static class ProcessCodeNames
    {
        /// <summary>A path's condition: "go to &lt;to&gt; after &lt;from&gt; &lt;action&gt;" (Auto: an automatic path).</summary>
        public static string PathCondition(string from, string? action, string to) =>
            CodeNames.Identifier($"Go To {to} After {from} {action ?? "Auto"}", "GoToPath");

        public static string StepEnter(string step) => CodeNames.Identifier($"On {step} Enter", "OnStepEnter");

        public static string StepExit(string step) => CodeNames.Identifier($"On {step} Exit", "OnStepExit");

        /// <summary>A sub-process's start forms: "start &lt;process&gt; on &lt;step&gt;".</summary>
        public static string SubProcess(string process, string step) => CodeNames.Identifier($"Start {process} On {step}", "StartSubProcess");

        /// <summary>An action's own code (the Flow designer's action panel): "on &lt;step&gt; &lt;action&gt;", in Saves/.</summary>
        public static string Action(string step, string action) => CodeNames.Identifier($"On {step} {action}", "OnAction");

        /// <summary>
        /// A grid's column's own code (a Dropdown column's choices, 2026-12-04): "&lt;grid&gt;&lt;column&gt;" by their codes, in
        /// Fields/ - a top-level field's own is its code alone, and may be the column's.
        /// </summary>
        public static string Column(string grid, string column) => CodeNames.Identifier($"{grid} {column}", "Column");
    }

    /// <summary>Which editor to open a path's condition file in (one of DesignDto.Editors).</summary>
    public record OpenConditionRequest(string? Editor);

    /// <summary>
    /// Opens a code file in an editor installed on this machine. Infrastructure: the implementation
    /// lives in WebApp.API and exists only in Development, like <see cref="IProcessCodeWriter"/>.
    /// </summary>
    public interface ICodeEditors
    {
        IReadOnlyList<string> Available { get; }

        /// <summary>Null when the editor was started, otherwise why not (for the user). Line: open there (1-based).</summary>
        string? Open(string editor, string file, int? line = null);
    }

    public sealed class NoCodeEditors : ICodeEditors
    {
        public IReadOnlyList<string> Available => [];
        public string? Open(string editor, string file, int? line = null) => Text.Of("designer.devOnlyOpenFiles");
    }

    public sealed class NoProcessCode : IProcessCodeWriter
    {
        public bool Enabled => false;
        public string? FindFile(Guid transitionId) => null;
        public string? FindStepCode(Guid stepId, bool exit) => null;
        public ConditionFileResult WriteStepCode(TemplateWorkflow design, TemplateWorkflowStep step, bool exit) =>
            new(null, Text.Of("designer.devOnlyStepCode"));
        public IReadOnlyList<PostWorkWrite> PostWorkWrites(TemplateWorkflow design) => [];
        public PostWorkResult WritePostWork(TemplateWorkflow design, IReadOnlyList<PostWorkChange> changes) =>
            new(Text.Of("designer.devOnlyStepCode"), []);
        public ConditionFileResult WriteRecord(TemplateWorkflow design, string table, Func<ProcessClassNames, string> content) =>
            new(null, Text.Of("common.devOnlyCode"));
        public RecordCheckResult AddRecordCheck(TemplateWorkflow design, string table, string column, Func<string, bool, string> check) =>
            new(false, Text.Of("common.devOnlyCode"));
        public RecordUpgradeResult UpgradeRecord(TemplateWorkflow design, string table) => new(false, null);
        public IReadOnlyDictionary<Guid, string> LookupTables(TemplateWorkflow design) => new Dictionary<Guid, string>();
        public IReadOnlyDictionary<Guid, string> PersonFields(TemplateWorkflow design) => new Dictionary<Guid, string>();
        public string? FindSubProcessCode(Guid relationId) => null;
        public ConditionFileResult WriteSubProcessCode(TemplateWorkflow design, TemplateWorkflowStep step, Guid relationId, string childName, string childForm) =>
            new(null, Text.Of("designer.devOnlySubProcessCode"));
        public ConditionFileResult Write(TemplateWorkflow design, TemplateWorkflowTransition path) =>
            new(null, Text.Of("designer.devOnlyConditions"));
        public bool IsUntouchedCondition(string file, Guid transitionId) => false;
        public string? RemoveCondition(Guid transitionId) => Text.Of("designer.devOnlyRemoveConditions");
        public string? WriteFormData(TemplateWorkflow design, string? rowIdFor = null) => null;
        public ConditionFileResult WriteRows(TemplateWorkflow design, string table, Func<ProcessClassNames, string> content) =>
            new(null, Text.Of("common.devOnlyCode"));
        public RecordCheckResult AddRowsCheck(TemplateWorkflow design, string table, string column, Func<string, string, string> check) =>
            new(false, Text.Of("common.devOnlyCode"));
        public ConditionFileResult WritePage(TemplateWorkflow design, Guid? stepId, string? stepName, string html, string? css = null) =>
            new(null, Text.Of("designer.devOnlyPages"));
        public ConditionFileResult EnsurePageFile(TemplateWorkflow design, Guid? stepId, string? stepName, string file, string fallbackHtml) =>
            new(null, Text.Of("designer.devOnlyPages"));
        public string? DeletePage(TemplateWorkflow design, Guid stepId) => Text.Of("designer.devOnlyPages");
        public IReadOnlyList<ProcessCodeFile> CodeFiles(TemplateWorkflow design) => [];
        public ConditionFileResult EnsureProcessFile(TemplateWorkflow design, string kind) =>
            new(null, Text.Of("designer.devOnlyOpenCode"));
        public ConditionFileResult WriteOrExtend(TemplateWorkflow design, string folder, string name, Func<ProcessClassNames, string> content, string marker, string line) =>
            new(null, Text.Of("common.devOnlyCode"));
        public string? FindActionCode(Guid actionId) => null;
        public ConditionFileResult WriteActionCode(TemplateWorkflow design, TemplateWorkflowStep step, TemplateWorkflowStepAction action) =>
            new(null, Text.Of("designer.devOnlyActionCode"));
        public IReadOnlyList<SaveFileText> SaveFiles(TemplateWorkflow design) => [];
        public int RemoveLines(string path, IReadOnlyCollection<string> lines) => 0;
        public ConditionFileResult WriteProcessFile(TemplateWorkflow design, string folder, string name, Func<ProcessClassNames, string> content) =>
            new(null, Text.Of("common.devOnlyCode"));
        public TableCodeResult EditTableCode(TemplateWorkflow design, TableCodeEdit edit, bool write) =>
            new(Text.Of("designer.devOnlyTables"), [], []);
        public IReadOnlyList<string> DeleteFieldCode(TemplateWorkflow design, Guid fieldId, string? code) => [];
        public IReadOnlyList<string> DeleteFieldFromPages(TemplateWorkflow design, string code) => [];
        public IReadOnlyList<CodeLocation> FieldLocations(TemplateWorkflow design, Guid fieldId, string code, string? pageFolder) => [];
        public bool IsProcessFile(string path) => false;
        public IReadOnlyDictionary<string, IReadOnlyList<Guid>> TableUsers(Guid owner, string space, IReadOnlyCollection<string> tables) =>
            new Dictionary<string, IReadOnlyList<Guid>>();
        public string? ReadProcessFile(string path) => null;
        public bool ReplaceProcessFile(string path, string was, string now) => false;
        public ProcessButtons Buttons(TemplateWorkflow design) => new([], null, []);
        public string? AddRowButton(TemplateWorkflow design, string command, string attribute, Func<string, string>? record) =>
            Text.Of("common.devOnlyCode");
        public string? AddStartButton(TemplateWorkflow design, string attribute) => Text.Of("common.devOnlyCode");
        public string? RemoveButton(TemplateWorkflow design, string? command, string label) => Text.Of("common.devOnlyCode");
        public ProcessClassNames? NamesOf(TemplateWorkflow design) => null;
        public (ListQuery? List, string? Problem) ListOf(TemplateWorkflow design, string command) => (null, null);
        public string? ReplaceList(ListQuery list, string body) => Text.Of("common.devOnlyCode");
    }
}
