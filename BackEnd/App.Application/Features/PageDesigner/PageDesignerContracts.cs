using App.Application.Texts;
using App.Application.Features.Engine;
using App.Application.Features.InstanceFlow.Dto;
using App.Application.Features.Versions;
using App.Domain.Entities;
using FluentValidation;

namespace App.Application.Features.PageDesigner
{
    // ---- What the page designer screen gets ----------------------------------------------------

    /// <summary>
    /// One page of a process being designed: the default page (StepId null) or a step's own page.
    /// Page is the layout with every active field placed (a field not placed yet is at the end), so
    /// the designer always shows all of them. Modes: how each step shows each field (no entry =
    /// hidden on that step; README "Layered visibility", layer 1).
    /// </summary>
    public record PageDesignDto
    {
        public Guid ProcessId { get; set; }
        /// <summary>Whether it takes new requests, its versions, and changes not saved as a version.</summary>
        public ProcessStateDto State { get; set; } = new();
        /// <summary>
        /// The process's code files not running yet (changed after the running code was built; development
        /// machine only): the screen says so, a value or rule from them does nothing until they run.
        /// </summary>
        public List<string> PendingCode { get; set; } = new();
        /// <summary>Why the process's latest code does not compile ("File.cs(12): message"); the last working code runs.</summary>
        public List<string> CodeErrors { get; set; } = new();
        public string ProcessName { get; set; } = string.Empty;
        /// <summary>The page being edited: null = the process's default page.</summary>
        public Guid? StepId { get; set; }
        /// <summary>True: this step has its own page file; false: it uses the default page.</summary>
        public bool IsOwnPage { get; set; }
        public List<PageDesignStepDto> Steps { get; set; } = new();
        /// <summary>The process's flow (cards and paths) for the step picker: a step is chosen on it.</summary>
        public List<FlowNodeDto> FlowNodes { get; set; } = new();
        public List<FlowEdgeDto> FlowEdges { get; set; } = new();
        public List<PageDesignFieldDto> Fields { get; set; } = new();
        public List<PageDesignModeDto> Modes { get; set; } = new();
        /// <summary>
        /// The page's page.html as written (every field, no step applied), or the automatic page when
        /// it has none yet. The designer edits this; the same file opens in Visual Studio / VS Code.
        /// </summary>
        public string Html { get; set; } = string.Empty;
        /// <summary>The page's page.css as written (null: none yet); the designer edits its own block in it.</summary>
        public string? Css { get; set; }
        /// <summary>The page folder's files that exist (page.html, page.css, page.js), full paths.</summary>
        public List<string> Files { get; set; } = new();
        /// <summary>Names in the HTML that match no field (a typo, or a deleted field).</summary>
        public List<string> UnknownFields { get; set; } = new();
        /// <summary>Pages can be saved here (development machine, README decision 4).</summary>
        public bool CanWrite { get; set; }
        public List<string> Editors { get; set; } = new();
        public List<string> DataTypes { get; set; } = new();
        /// <summary>What a table's column can be (no nested tables, no files; Reference: a Dropdown column, 2026-12-04).</summary>
        public List<string> ColumnTypes { get; set; } = new();
        public List<string> FieldModes { get; set; } = new();
        /// <summary>
        /// The process's code (development machine): its form and process classes and every named
        /// command, each opened in Visual Studio / VS Code from the designer.
        /// </summary>
        public List<ProcessCodeItemDto> Code { get; set; } = new();
        /// <summary>The product's tables and columns (App.Sdk.Tables) the Data panel offers to drag onto the page.</summary>
        public List<DataTableDto> DataTables { get; set; } = new();
        /// <summary>The process's own tables ([DataModel] classes, SDK 1.7), in the Data panel above the product tables.</summary>
        public List<ProcessTableDto> ProcessTables { get; set; } = new();
        /// <summary>What the process's own data could not do at the last making of its tables: a migration that failed (IProcessDataWarnings).</summary>
        public List<string> DataWarnings { get; set; } = new();
        /// <summary>The column types "+ Add table" offers (TableCode.Types).</summary>
        public List<string> TableColumnTypes { get; set; } = new();
        /// <summary>What a person dropped on the page (Started by / Acting user) can also fill.</summary>
        public List<DataColumnDto> PersonColumns { get; set; } = new();
        /// <summary>
        /// After a field was deleted (2026-12-01): the lines of the process code that still name it ("file:line") - the
        /// designer removed the lines it wrote for it (in Saves/, in the steps' Post-work) that were still as it wrote them;
        /// these are the developer's to change (until then the code does not compile). After a field was taken off a step's
        /// Post-work ("Write to a table…"): the lines of that block that still name it, changed by hand - the developer's to take
        /// out. After "Edit table…" (2026-12-02): the lines that still use a column it renamed or removed. Empty otherwise.
        /// </summary>
        public List<string> CodeToFix { get; set; } = new();
        /// <summary>
        /// After "Write to a table" wrote this process's row's code (WriteToRequest.Steps and Editor): the file it opened in the
        /// editor - the first step's Post-work, at the field's line - as shown from the process-code root
        /// ("LeaveRequest/Steps/OnStartExit.cs"). Null: nothing was opened (nothing written, or no editor given).
        /// </summary>
        public string? OpenedCode { get; set; }
        /// <summary>
        /// The buttons in the process's code that start another process, as written now (2026-12-05; IProcessCodeWriter.Buttons): each
        /// list's row buttons ([RowAction] on its command) and the page's start buttons ([StartButton] on the process class).
        /// </summary>
        public List<PageButtonDto> Buttons { get; set; } = new();
    }

    /// <summary>
    /// A button that starts another process (PageDesignDto.Buttons): Command - the list's command whose rows carry it ([RowAction]);
    /// null: a start button on the process's pages ([StartButton]). Process: the process it starts, by name. Its line in the code (File
    /// as shown, Path, Line) is what "Go to code" opens.
    /// </summary>
    public record PageButtonDto
    {
        public string? Command { get; set; }
        public string Label { get; set; } = string.Empty;
        public string Process { get; set; } = string.Empty;
        public string File { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
        public int Line { get; set; }
    }

    /// <summary>
    /// What "Add a row button…" / "Add a start button…" offers (GET PageDesign/{id}/Buttons): the processes a button may start - the
    /// ones the caller may design whose code runs - each with the fields its start form can be filled in, and, for a list, the table its
    /// rows come from (Table; null: not one table, or a start button) - a Dropdown of that table takes the row's record.
    /// </summary>
    public record ButtonChoicesDto
    {
        public string? Table { get; set; }
        public List<ButtonProcessDto> Processes { get; set; } = new();
    }

    /// <summary>A process a button may start: its Id, name and the fields a button fills (Code, Label, DataType; a Dropdown's PicksFrom).</summary>
    public record ButtonProcessDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<PageDesignFieldDto> Fields { get; set; } = new();
    }

    /// <summary>
    /// A table of the process: its class, its file, and whether the running API has it (IsCreated: compiled,
    /// so its table was made; false: written but its code has not compiled yet).
    /// </summary>
    public record ProcessTableDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Path { get; set; }
        public bool IsCreated { get; set; }
        public int ColumnCount { get; set; }
        /// <summary>
        /// What its table could not take as the class says, at the last making of the tables (a column whose type or NULL
        /// differs, one the class no longer has...): each says what to do; empty when the table is as the class.
        /// </summary>
        public List<string> Warnings { get; set; } = new();
        /// <summary>
        /// The fields written to this process's row of the table (owner's decision 2026-12-01), by their labels: the lines of the
        /// steps' Post-work as the code is now (IProcessCodeWriter.PostWorkWrites; the binding lives in the code only).
        /// </summary>
        public List<string> WrittenBy { get; set; } = new();
        /// <summary>
        /// The ready values written to this process's row of the table (owner's decision 2026-12-01: the person who started, now -
        /// no field), as the steps' Post-work is now: each column with its value, its steps and its lines.
        /// </summary>
        public List<ReadyValueWriteDto> ReadyValues { get; set; } = new();
        /// <summary>
        /// The other processes that use the table (2026-12-06; DataCatalog.UsersOf), by name: their tables pointing to it and, where the
        /// code is written, their code naming its class. Empty: none.
        /// </summary>
        public List<string> UsedBy { get; set; } = new();
    }

    /// <summary>
    /// A ready value a column of this process's row gets (PageDesignerService.WriteValueAsync): Value - Initiator (the person who
    /// started) or Now (ReadyValues) -, the steps whose Post-work writes it, and each line that does ("Write", file, line: what
    /// "Go to code" opens).
    /// </summary>
    public record ReadyValueWriteDto
    {
        public string Column { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public List<Guid> Steps { get; set; } = new();
        public List<FieldCodeDto> Code { get; set; } = new();
    }

    /// <summary>A table of the Data panel. HasId: a record can be picked (link tables have no Id). DefaultText: what a record reads as.</summary>
    public record DataTableDto
    {
        public string Name { get; set; } = string.Empty;
        /// <summary>One of the process's own tables (shown first); false: another process's, a shared module's or a product table.</summary>
        public bool IsOwn { get; set; }
        /// <summary>
        /// Another process's table (2026-12-06: the table stays that process's, this one reads and writes it; shown second): that
        /// process's name. Null: the process's own, a shared module's or a product table.
        /// </summary>
        public string? Process { get; set; }
        /// <summary>A shared module's table (SDK 1.14: every process reads it; shown third); false with IsOwn and no Process: a product table.</summary>
        public bool IsShared { get; set; }
        public bool HasId { get; set; }
        public List<DataColumnDto> Columns { get; set; } = new();
        public List<string> DefaultText { get; set; } = new();
        /// <summary>
        /// One of the process's own tables: why the per-action "This process's row" (WriteToRequest.UpdateProcessRow) cannot go
        /// into it (it has no column referencing WorkflowInstance; the sentence the backend refuses with,
        /// DataCode.ProcessRowProblem); null: it can, or not an own table. The screen no longer offers that row (2026-12-01:
        /// this process's row written in the steps' Post-work, WriteToRequest.Steps, needs no such column); kept for the
        /// contract, as UpdateReadRow.
        /// </summary>
        public string? ProcessRowProblem { get; set; }
    }

    /// <summary>
    /// A column: its C# type name; FieldType: the field data type it can fill (null: none, e.g. a Guid). A column of a table
    /// made from a model (the process's own, another process's or a shared module's, 2026-12-01) also says what it points to, its length and
    /// whether it is required; a product table's and a person's say nothing (null, null, false).
    /// </summary>
    public record DataColumnDto
    {
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string? FieldType { get; set; }
        public bool IsText { get; set; }
        public bool IsGuid { get; set; }
        /// <summary>The table a reference column points to, by the name the Data panel gives it (DataTableDto.Name); null: none.</summary>
        public string? References { get; set; }
        /// <summary>A text column's [MaxLength]; null: no limit, not text, or not known.</summary>
        public int? Length { get; set; }
        /// <summary>NOT NULL - what the table dialog's Required tick writes (TableCode.Property: no "?"); the Id is too.</summary>
        public bool IsRequired { get; set; }
        /// <summary>
        /// A column of one of the process's own tables: the ready values it takes (ReadyValues.Fits - Initiator into an Id column
        /// that points to User or to no table, Now into a date-time column); empty otherwise.
        /// </summary>
        public List<string> ReadyValues { get; set; } = new();
    }

    /// <summary>
    /// One piece of the process's code. Kind: FormData, Process or Command. Name: the command name
    /// page.js calls (the class name for the other two). Path: its file, null when not
    /// written yet. IsCompiled: the running process code has it (a file just written runs as soon as it compiles).
    /// </summary>
    public record ProcessCodeItemDto
    {
        public string Kind { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Path { get; set; }
        public bool IsCompiled { get; set; }
        /// <summary>What the panel shows when Name is not readable (a Lookup: its field's label).</summary>
        public string? Label { get; set; }
    }

    public record PageDesignStepDto
    {
        public Guid StepId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string StepType { get; set; } = string.Empty;
        public bool HasOwnPage { get; set; }
        /// <summary>How a field shows on this kind of step unless changed (FieldModes.DefaultFor). Every step has a page.</summary>
        public string DefaultMode { get; set; } = string.Empty;
        /// <summary>Top-level fields this step shows differently from DefaultMode (the designer marks them).</summary>
        public List<Guid> ChangedFields { get; set; } = new();
    }

    public record PageDesignFieldDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string DataType { get; set; } = string.Empty;
        public int SortOrder { get; set; }
        /// <summary>A process has stored a value for it: its data type can no longer change.</summary>
        public bool InUse { get; set; }
        /// <summary>A table's column: the table field (columns are not placed on the page; the table is).</summary>
        public Guid? ParentFieldId { get; set; }
        /// <summary>
        /// Where the steps' Post-work writes it into this process's rows (owner's decision 2026-12-01): each column with the steps
        /// whose Post-work writes it there, as the code is now (IProcessCodeWriter.PostWorkWrites). Empty: none.
        /// </summary>
        public List<FieldWriteDto> WritesTo { get; set; } = new();
        /// <summary>
        /// A Dropdown (a Reference field): the table it picks from, by the name the Data panel gives it (DataTableDto.Name), as its
        /// [Lookup] code reads it now (the one table it queries; IProcessCodeWriter.LookupTables) - it is written only into a
        /// column that points to that table. Null: not a Dropdown, or its code reads no table or several (any Id column then).
        /// A person piece's is User. A grid's Dropdown column (2026-12-04) says it too, read the same way from its [Lookup].
        /// </summary>
        public string? PicksFrom { get; set; }
        /// <summary>
        /// A person piece (the Add list's Started by / Acting person, owner's request 2026-12-02): whose person its read-only value
        /// is - Initiator or Actor (DataCatalog.People) - as its [FieldDefault] code reads now (IProcessCodeWriter.PersonFields).
        /// Null: not one. The designer draws it read-only with a placeholder (no real person while designing).
        /// </summary>
        public string? Person { get; set; }
    }

    /// <summary>
    /// A column of this process's row of a table a field is written to, and the steps whose Post-work writes it. OpenedBy (2026-12-05):
    /// the row is the record chosen in this Dropdown (its field's Id) - a new one when none is chosen; null: this process's row.
    /// </summary>
    public record FieldWriteDto
    {
        public string Table { get; set; } = string.Empty;
        public string Column { get; set; } = string.Empty;
        public List<Guid> Steps { get; set; } = new();
        public Guid? OpenedBy { get; set; }
    }

    /// <summary>ReadOnly, Editable or Required (no entry: hidden on that step).</summary>
    public record PageDesignModeDto
    {
        public Guid StepId { get; set; }
        public Guid FieldId { get; set; }
        public string Mode { get; set; } = string.Empty;
    }

    // ---- Requests ----------------------------------------------------------------------------

    /// <summary>
    /// ParentFieldId: add a column to that table. The field's code (its C# property name) is made from
    /// the label when the field is added and never changes after (process code and page.html use it).
    /// </summary>
    public record SaveFieldRequest(string? Label, string? DataType, Guid? ParentFieldId = null);

    /// <summary>Mode null: the field is hidden on the step.</summary>
    /// <summary>How one step shows one field; Mode null: hidden there.</summary>
    public record FieldModeChange(Guid StepId, Guid FieldId, string? Mode);

    /// <summary>Any number of steps and fields at once (one step, or "every step").</summary>
    public record SetModesRequest(List<FieldModeChange>? Changes);

    /// <summary>The page's new page.html.</summary>
    /// <summary>The page's new page.html, and its page.css when the designer changed styles (null: left as it is).</summary>
    public record SavePageRequest(string? Html, string? Css = null);

    /// <summary>File: page.html, page.css or page.js (written first as a skeleton when it does not exist).</summary>
    public record OpenPageRequest(string? Editor, string? File = "page.html");

    /// <summary>Kind: Command; Name: what page.js calls. Editor: open the new file in it (optional).</summary>
    /// <summary>
    /// A new process table (Data panel → "+ Add table"): its name (a C# class name, singular) and its
    /// columns; the C# is written once (Models/&lt;Name&gt;.cs) and opened in Editor when given.
    /// </summary>
    public record AddTableRequest(string? Name, List<TableColumnRequest>? Columns, string? Editor);

    /// <summary>
    /// "Edit table…" on a table of the process (2026-12-02): every column it has (Was: its name now; the Id is not one) and the
    /// new ones (Was null), as the dialog shows them. Confirmed: the person was told what would be lost (TableEditDto.Confirm)
    /// and goes on - without it, a change that loses values is refused.
    /// </summary>
    public record EditTableRequest(List<EditColumnRequest>? Columns, bool Confirmed = false);

    /// <summary>
    /// A column of the "Edit table…" dialog. Was: the column's name now (null: a new column, as "+ New table" takes it). Name: its
    /// name after. Type: one of PageDesignDto.TableColumnTypes (null: as it is - a type the dialog does not offer). Required,
    /// Length (text; null: no limit) and References (a Reference's table; null: none) as the column is to be. Remove: it goes.
    /// </summary>
    public record EditColumnRequest(string? Was, string? Name, string? Type, bool? Required, int? Length, string? References, bool Remove = false);

    /// <summary>
    /// What "Edit table…" will do (POST .../Tables/{table}/Edit/Check; nothing is written): one sentence per change (Changes),
    /// the values a change deletes, which the person confirms first (Confirm), the lines of the process's code that use a
    /// renamed or removed column and that the designer does not change ("file:line" - CodeToChange: change them after), and
    /// the files it writes (Files, shown from the process-code root: the class, the lines it follows in, the migration's two).
    /// </summary>
    public record TableEditDto
    {
        public List<string> Changes { get; set; } = new();
        public List<string> Confirm { get; set; } = new();
        public List<string> CodeToChange { get; set; } = new();
        public List<string> Files { get; set; } = new();
    }

    /// <summary>
    /// Type: one of PageDesignDto.TableColumnTypes. Reference: References names the table it points to (a
    /// product table or a table of this process). Length: Text only (none: unlimited).
    /// </summary>
    public record TableColumnRequest(string? Name, string? Type, bool? Required, int? Length, string? References);

    /// <summary>
    /// An input dropped on the page ("Add" list): a field of DataType with Label. Read: its value comes from
    /// a table (Table: this process's or a product table; or Initiator / Actor for a person) - the field is
    /// then read-only on every step and the backend writes its [FieldDefault] code once.
    /// </summary>
    public record AddInputRequest(string? Label, string? DataType, ReadFromRequest? Read, WriteToRequest? Write = null);

    /// <summary>
    /// Write to a table: the field's value goes into Column of this process's Table. Steps (owner's decision 2026-12-01, the
    /// screen's default "This process's row"): into this process's row - its Id is the process's Id - in the Post-work of each
    /// step given ([StepExit], Steps/On&lt;Step&gt;Exit.cs: the row opened and saved by Saves/&lt;Table&gt;Record.cs, one line per
    /// field); the field's steps for that column become these - a step left out loses the line the designer wrote, an empty
    /// list (an existing field only) takes the field off the column; ActionId is not used. Null: on ActionId - a new row
    /// (linked to the request), or (UpdateReadRow) the row the field's Read finds in the same table, or (UpdateProcessRow,
    /// 2026-11-28; no longer offered on screen) the row this process wrote, found by the table's reference to WorkflowInstance.
    /// What is written to a business table, and when, lives in visible code the designer starts and the developer owns; the
    /// product never copies form data to a table by itself. Editor (with Steps; one of PageDesignDto.Editors, optional): when
    /// code was written, the first step's Post-work opens in it at the field's line (PageDesignDto.OpenedCode), as "+ New
    /// table" opens its class. OpenedBy (with Steps; 2026-12-05): the row is the record chosen in this Dropdown of the form (its
    /// field's Id; it picks from Table) - a chosen record is updated, none chosen adds a new one - opened and saved by
    /// Saves/&lt;Table&gt;Record.cs; Table may then be a shared table or (2026-12-06) another process's table too.
    /// </summary>
    public record WriteToRequest(string? Table, string? Column, Guid? ActionId, bool UpdateReadRow, bool UpdateProcessRow = false, List<Guid>? Steps = null,
        string? Editor = null, Guid? OpenedBy = null);

    /// <summary>
    /// A grid's rows written to one of this process's tables (SDK 1.18; right click a grid → "Write to a table…"): one table row per
    /// grid row, its Id the grid row's. Table: one of this process's, holding a reference to WorkflowInstance (whose rows they are).
    /// Columns: each grid column and the table column it goes into (Column null: not written). Steps: the steps whose Post-work
    /// writes the rows - the grid's steps become these; an empty list takes the grid off the table. Editor: as WriteToRequest's.
    /// </summary>
    public record WriteGridRequest(string? Table, List<GridColumnWrite>? Columns, List<Guid>? Steps, string? Editor = null);

    /// <summary>A grid column (ColumnId: its field's Id) and the table column it is written to (null: none).</summary>
    public record GridColumnWrite(Guid ColumnId, string? Column);

    /// <summary>
    /// A ready value into a column of this process's row of a table (the Tables list → "Write a ready value…"; owner's decision
    /// 2026-12-01): Value - Initiator (the person who started) or Now (ReadyValues) - into Column, in the Post-work of each step
    /// given, without any field; the steps it is written on become these, an empty list takes it off the column. Editor (one of
    /// PageDesignDto.Editors, optional): when code was written, the first step's Post-work opens in it at the line.
    /// </summary>
    public record WriteValueRequest(string? Column, string? Value, List<Guid>? Steps, string? Editor = null);

    /// <summary>
    /// Which value: Column of the row whose FilterColumn is FilterBy (Initiator, Actor, or a record-picking
    /// field's code; none: the first row - this process's tables only). Refresh: written again on every
    /// step. Person (instead of Table): whose - Initiator, Actor, InitiatorManager or a record-picking
    /// field's code - and Column is what of them (Name, Email, Position, Department, a User column); a person piece (a Reference
    /// field, AddInputRequest.DataType "Reference") is Initiator or Actor with Column "Person" - the person themself.
    /// </summary>
    public record ReadFromRequest(string? Table, string? Column, string? FilterColumn, string? FilterBy, bool Refresh, string? Person = null);

    /// <summary>
    /// Kind: FormData, Process, Command or Lookup; Name: the command name / the field's GUID (ignored
    /// for the first two). Or Path (+ Line): a file of the process code, opened at that line.
    /// </summary>
    public record OpenCodeRequest(string? Editor, string? Kind, string? Name, string? Path = null, int? Line = null);

    /// <summary>A place where a field shows up (its "Go to code" list): Kind, the file as shown, its full path, the line.</summary>
    public record FieldCodeDto
    {
        public string Kind { get; set; } = string.Empty;
        public string File { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
        public int? Line { get; set; }
    }

    /// <summary>
    /// A table dropped on the page as "pick one record": a Reference field (Label) whose choices are the
    /// table's records, shown by TextColumns; each fill puts a column of the chosen record into a field
    /// (an existing one by FieldId, or a new one named NewLabel). Writes Fields/&lt;Code&gt;.cs once. The same request to a grid
    /// (POST PageDesign/Fields/{grid}/Pickers, 2026-12-04) makes a Dropdown column of it instead: no fills, no Write, its
    /// choices per row in Fields/&lt;Grid&gt;&lt;Column&gt;.cs.
    /// </summary>
    public record AddPickerRequest(string? Table, string? Label, List<string>? TextColumns, List<PickerFillRequest>? Fills, WriteToRequest? Write = null);

    public record PickerFillRequest(string? Column, Guid? FieldId, string? NewLabel);

    /// <summary>
    /// A table dropped on the page as a list: command Name (what &lt;bpm-list command&gt; calls), the
    /// Columns shown (Id always sent), optional order, and an optional filter: FilterColumn (a Guid
    /// column) equal to FilterBy - Initiator, Actor, or a record-picking field's code. Writes Commands/&lt;Name&gt;.cs once.
    /// Related (2026-12-06): columns of the tables the row's Id columns point to - LeaveTypesId's LeaveType, EmployeeId's FirstName -,
    /// each under the name the rows give it; the Id column it is read by stays in the rows.
    /// </summary>
    public record AddListRequest(string? Table, string? Name, List<string>? Columns, string? OrderBy, bool Descending, string? FilterColumn, string? FilterBy,
        List<RelatedColumnRequest>? Related = null);

    /// <summary>"Add New / Edit / Delete…" on a list (2026-12-06): the name of the process made for its records (empty: "&lt;Table&gt; record").</summary>
    public record RecordProcessRequest(string? Name);

    /// <summary>A list's related column: Column, an Id column of the list's table that points to a table; Shows, a column of that table; Name, the rows' name for it.</summary>
    public record RelatedColumnRequest(string? Column, string? Shows, string? Name);

    /// <summary>A related column checked (DataCode.ListBody): its name in the rows, the Id column it is read by, the table that column points to, its column.</summary>
    public sealed record ListRelated(string Name, string Column, DataTableInfo Target, string Shows);

    /// <summary>
    /// What a list shows now, read back from its command for "Edit list…" (2026-12-06): its table (as the Records from list names it),
    /// the columns its rows hold (without the Id that always comes along; an Id column a related column is read by too), the related
    /// columns, the order and the filter, in AddListRequest's terms. Its edit is sent as an AddListRequest (Table and Name are the
    /// list's own).
    /// </summary>
    public class ListSettingsDto
    {
        public string Table { get; set; } = string.Empty;
        public List<string> Columns { get; set; } = [];
        public List<RelatedColumnDto> Related { get; set; } = [];
        public string? OrderBy { get; set; }
        public bool Descending { get; set; }
        public string? FilterColumn { get; set; }
        public string? FilterBy { get; set; }
    }

    /// <summary>A list's related column as its code has it: the Id column it is read by, the column of the table it points to, the rows' name for it.</summary>
    public class RelatedColumnDto
    {
        public string Column { get; set; } = string.Empty;
        public string Shows { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>
    /// A button that starts the process ProcessId (one of ButtonChoicesDto.Processes), its Label, and its Fills: the started form's
    /// fields and what fills each.
    /// </summary>
    public record AddButtonRequest(Guid? ProcessId, string? Label, List<ButtonFillRequest>? Fills);

    /// <summary>
    /// Field (the started form's field, its code) is filled with From: a row button's - a property of the row (a column of the list);
    /// a start button's - a field of this form (its code). Record (a row button only): the row's record goes into Field, a Dropdown.
    /// </summary>
    public record ButtonFillRequest(string? Field, string? From, bool Record = false);

    public class SaveFieldRequestValidator : AbstractValidator<SaveFieldRequest>
    {
        public SaveFieldRequestValidator()
        {
            RuleFor(x => x.Label).NotEmpty().WithMessage(_ => Text.Of("pageDesigner.fieldLabelRequired")).FieldLabel();
            RuleFor(x => x.DataType).NotEmpty().WithMessage(_ => Text.Of("pageDesigner.chooseFieldType"));
        }
    }

    public class AddInputRequestValidator : AbstractValidator<AddInputRequest>
    {
        public AddInputRequestValidator() => RuleFor(x => x.Label).FieldLabel();
    }

    public class AddPickerRequestValidator : AbstractValidator<AddPickerRequest>
    {
        public AddPickerRequestValidator()
        {
            RuleFor(x => x.Label).FieldLabel();
            RuleForEach(x => x.Fills).ChildRules(fill => fill.RuleFor(f => f.NewLabel).FieldLabel());
        }
    }

    /// <summary>A field's label fits its column - the one rule for every way a field is made (a field, an input, a picker and its fills).</summary>
    internal static class FieldLabelRule
    {
        public static IRuleBuilderOptions<T, string?> FieldLabel<T>(this IRuleBuilder<T, string?> rule) =>
            rule.MaximumLength(TemplateWorkflowField.LabelMaxLength)
                .WithMessage(_ => Text.Of("pageDesigner.fieldLabelTooLong", new { max = TemplateWorkflowField.LabelMaxLength }));
    }
}
