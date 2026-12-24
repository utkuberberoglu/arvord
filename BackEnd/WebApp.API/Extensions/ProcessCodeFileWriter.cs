using App.Application.Features.Designer;
using App.Application.Features.PageDesigner;
using App.Application.Features.Pages;
using App.Domain.Entities;
using System.Text;
using System.Text.RegularExpressions;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// Development only (README decision 4): writes process-code skeletons into App.Processes.
    /// The process class is found by its [Process("template-guid")], never by name; the first file
    /// of a new process also writes the process class and its form class (one file, the fields in the
    /// designer's block - FormCode). Each condition is its own file under Paths/, each named command
    /// under Commands/. Existing files are never overwritten (the form file's block is the designer's
    /// to rewrite; a Saves/ file or a step's Post-work only gets lines added above its marker, or a
    /// table's block - StepCode - and loses the lines the designer wrote while they are as written; a
    /// block of the first shape gets the present save lines when its table's record file is written new; an action's save line
    /// as the Flow designer wrote it becomes the line saying the step's Post-work saves the row once that Post-work does, the
    /// record file made to give both the same row in a press - FlowCode.SavedByPostWork, RecordCode.Share; a table's class and
    /// the designer's lines using its columns change as the Data panel's "Edit table…" says - ModelCode -, with its migration;
    /// a deleted field's own files, a Dropdown's line filling it, and its element and rule on every page go - DeleteFieldCode,
    /// DeleteFieldFromPages). The code runs as soon as it compiles (LiveProcessCode on a development machine).
    /// </summary>
    public sealed partial class ProcessCodeFileWriter(string root, IPageStore pages) : IProcessCodeWriter
    {
        public bool Enabled => true;

        public string? FindFile(Guid transitionId) =>
            SourceFiles().FirstOrDefault(file => File.ReadAllText(file).Contains($"[Transition(\"{transitionId}\")]", StringComparison.OrdinalIgnoreCase));

        public ConditionFileResult Write(TemplateWorkflow design, TemplateWorkflowTransition path)
        {
            if (FindFile(path.Id) is string existing)
                return new ConditionFileResult(existing, null);

            var process = FindProcess(design.Id) ?? CreateProcess(design);
            if (!process.IsPartial)
                return new ConditionFileResult(null, App.Application.Texts.Text.Of("processCode.makePartialCondition", new { className = process.ClassName, file = Path.GetFileName(process.File) }));

            var steps = design.TemplateWorkflowSteps.ToDictionary(s => s.Id);
            var action = steps.GetValueOrDefault(path.Fromstepid)?.TemplateWorkflowStepActions.FirstOrDefault(a => a.Id == path.Templateworkflowstepactionid);
            var from = steps.GetValueOrDefault(path.Fromstepid)?.Name ?? "From";
            var to = steps.GetValueOrDefault(path.Tostepid)?.Name ?? "To";
            var method = ProcessCodeNames.PathCondition(from, action?.Actionname, to);

            var folder = Path.Combine(process.Folder, ProcessCodeFolders.Paths);
            Directory.CreateDirectory(folder);
            var file = Unique(folder, method);
            var names = new ProcessClassNames(process.Namespace, process.ClassName, process.FormName, Path.GetFileNameWithoutExtension(file));
            File.WriteAllText(file, FlowCode.Condition(names, path.Id, from, action?.Actionname, to), Encoding.UTF8);
            return new ConditionFileResult(file, null);
        }

        public bool IsUntouchedCondition(string file, Guid transitionId) =>
            IsProcessFile(file) && FlowCode.IsUntouchedCondition(File.ReadAllText(file), transitionId);

        public string? RemoveCondition(Guid transitionId)
        {
            if (FindFile(transitionId) is not string file)
                return App.Application.Texts.Text.Of("processCode.noConditionFile");
            if (!IsUntouchedCondition(file, transitionId))
                return App.Application.Texts.Text.Of("processCode.conditionChangedByHand");
            File.Delete(file); // only this file: it holds nothing but the skeleton
            return null;
        }

        // ---- Step enter / exit code (SDK 1.10) -------------------------------------------------------

        public string? FindStepCode(Guid stepId, bool exit) =>
            SourceFiles().FirstOrDefault(file => File.ReadAllText(file).Contains($"[{(exit ? "StepExit" : "StepEnter")}(\"{stepId}\")]", StringComparison.OrdinalIgnoreCase));

        public ConditionFileResult WriteStepCode(TemplateWorkflow design, TemplateWorkflowStep step, bool exit)
        {
            if (FindStepCode(step.Id, exit) is string existing)
                return new ConditionFileResult(existing, null);
            return WriteProcessFile(design, ProcessCodeFolders.Steps, exit ? ProcessCodeNames.StepExit(step.Name) : ProcessCodeNames.StepEnter(step.Name),
                names => StepSkeleton(names, step, exit));
        }

        // A step's Pre-work or Post-work as the designer first writes it (the Flow designer's ⚡ buttons, and a step's Post-work
        // the page designer makes for "Write to a table"): the method, two comments, "return StepResult.Continue();".
        private static string StepSkeleton(ProcessClassNames names, TemplateWorkflowStep step, bool exit)
        {
            var attribute = exit ? "StepExit" : "StepEnter";
            var what = exit
                ? $"Post-work of \"{step.Name}\": runs when the step is left, whatever the action - after the action's own code, before the paths"
                : $"Pre-work of \"{step.Name}\": runs each time the step opens (request.IsRevisit: the process was here before)";
            return $$"""
                using App.Sdk;

                namespace {{names.Namespace}}
                {
                    public sealed partial class {{names.ClassName}}
                    {
                        /// <summary>{{what}}.</summary>
                        [{{attribute}}("{{step.Id}}")] // the step's Id: "{{step.Name}}"
                        public StepResult {{names.FileName}}(StepRequest<{{names.FormName}}> request)
                        {
                            // request.Form holds the fields; what you set on it is saved.
                            // To stop the action, return StepResult.Reject("your sentence"): the person sees the sentence and nothing is saved.
                            return StepResult.Continue();
                        }
                    }
                }

                """;
        }

        // ---- This process's rows written in the steps' Post-work (owner's decision 2026-12-01) --------------

        public IReadOnlyList<PostWorkWrite> PostWorkWrites(TemplateWorkflow design)
        {
            if (FindProcess(design.Id) is not { } process)
                return [];
            var steps = design.TemplateWorkflowSteps.Select(s => s.Id).ToHashSet();
            var prefix = process.Folder + Path.DirectorySeparatorChar;
            var found = new List<PostWorkWrite>();
            foreach (var file in SourceFiles().Where(f => f.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            {
                var text = File.ReadAllText(file);
                if (!text.Contains(DataCode.PostWorkMarkerStart, StringComparison.Ordinal))
                    continue; // no block in it: not read by the parser
                found.AddRange(StepCode.Writes(text).Where(w => steps.Contains(w.StepId))
                    .Select(w => new PostWorkWrite(w.StepId, w.Table, w.Column, w.Field, file, Shown(file), w.Line, w.Value, w.Text, w.OpenedBy)));
            }
            return found;
        }

        public PostWorkResult WritePostWork(TemplateWorkflow design, IReadOnlyList<PostWorkChange> changes)
        {
            // Every change is worked out on the texts first (a step's new file too); a refusal leaves every file as it is.
            var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var made = new Dictionary<Guid, string>();
            var taken = new List<(string Path, PostWorkChange Change)>();
            foreach (var change in changes)
            {
                var path = made.GetValueOrDefault(change.Step.Id) ?? FindStepCode(change.Step.Id, exit: true);
                if (path is null)
                {
                    if (!change.Adds)
                        continue; // no Post-work: nothing to take out
                    var process = FindProcess(design.Id) ?? CreateProcess(design);
                    if (!process.IsPartial)
                        return new PostWorkResult(App.Application.Texts.Text.Of("processCode.makePartial", new { className = process.ClassName, file = Path.GetFileName(process.File) }), []);
                    path = Unique(Path.Combine(process.Folder, ProcessCodeFolders.Steps), ProcessCodeNames.StepExit(change.Step.Name), texts.Keys);
                    var names = new ProcessClassNames(process.Namespace, process.ClassName, process.FormName, Path.GetFileNameWithoutExtension(path));
                    texts[path] = StepSkeleton(names, change.Step, exit: true);
                    made[change.Step.Id] = path;
                }
                var text = texts.TryGetValue(path, out var planned) ? planned : File.ReadAllText(path);
                if (change.Lines is { } lines)
                {
                    var (next, error) = StepCode.Add(text, change.Step.Id, change.Table, lines, SavesASentence(design, change.Table), change.Opened);
                    if (next is null)
                        return new PostWorkResult(App.Application.Texts.Text.Of("processCode.postWorkNotChanged", new { step = change.Step.Name, file = Shown(path), error }), []);
                    texts[path] = next;
                }
                else if (change.Grid?.Lines is { } gridLines)
                {
                    // A grid's rows (SDK 1.18): the columns' lines in its loop, or the loop itself the first time.
                    var (next, error) = StepCode.AddRows(text, change.Step.Id, change.Table, change.Grid.Code, change.Grid.Label, gridLines);
                    if (next is null)
                        return new PostWorkResult(App.Application.Texts.Text.Of("processCode.postWorkNotChanged", new { step = change.Step.Name, file = Shown(path), error }), []);
                    texts[path] = next;
                }
                else
                {
                    // A block an action of the step sets the row for stays, even with no field's line: it saves what the action set
                    // (a grid's loop too, while an action of the step opens its rows).
                    var keep = ActionFiles(change.Step).Any(f => Text(f, texts) is var code
                        && (code.Contains(DataCode.RecordFile(change.Table) + ".Open(", StringComparison.Ordinal)
                            || code.Contains(DataCode.RowsFile(change.Table) + ".Open(", StringComparison.Ordinal)));
                    if (StepCode.Remove(text, change.Step.Id, change.Table, change.Field, change.Column, change.Value, keep) is string removed)
                        texts[path] = removed;
                    if (change.Field is not null)
                        taken.Add((path, change)); // a ready value names no field: nothing of it is looked for after
                }
            }
            // A step whose Post-work saves the row now: its actions' own code leaves the save to it (the save line the designer wrote).
            if (FindProcess(design.Id) is { } owner)
                foreach (var change in changes.Where(c => c.Lines is not null).DistinctBy(c => (c.Step.Id, c.Table)))
                    if ((made.GetValueOrDefault(change.Step.Id) ?? FindStepCode(change.Step.Id, exit: true)) is string postWork
                        && StepCode.SavesRow(Text(postWork, texts), change.Step.Id, change.Table))
                        LeaveSaveToPostWork(owner, change.Step, change.Table, postWork, texts);
            foreach (var (path, text) in texts)
            {
                var exists = File.Exists(path);
                if (exists && File.ReadAllText(path) == text)
                    continue;
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: !exists || StartsWithBom(path)));
            }
            // What still names a field taken out of a block: changed by hand, the developer's to take out.
            var left = taken
                .SelectMany(t => StepCode.Naming(texts.GetValueOrDefault(t.Path) ?? File.ReadAllText(t.Path), t.Change.Step.Id, t.Change.Table, t.Change.Field!)
                    .Select(line => $"{Shown(t.Path)}:{line}"))
                .Distinct()
                .ToList();
            return new PostWorkResult(null, left);
        }

        public ConditionFileResult WriteRecord(TemplateWorkflow design, string table, Func<ProcessClassNames, string> content)
        {
            if (SaveFiles(design).FirstOrDefault(f => f.Name == DataCode.RecordFile(table)) is { } existing)
                return new ConditionFileResult(existing.Path, null);
            var written = WriteProcessFile(design, ProcessCodeFolders.Saves, DataCode.RecordFile(table), content);
            if (written.Error is not null || FindProcess(design.Id) is not { } process)
                return written;
            // The table's blocks still saving the way of a first-shape record (the record was deleted, this one is new) fit it now.
            var marker = DataCode.PostWorkMarker(table);
            foreach (var file in SourceFiles().Where(f => f.StartsWith(process.Folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            {
                var text = File.ReadAllText(file);
                if (text.Contains(marker, StringComparison.Ordinal) && StepCode.Upgrade(text, table) is string upgraded)
                    File.WriteAllText(file, upgraded, new UTF8Encoding(encoderShouldEmitUTF8Identifier: StartsWithBom(file)));
            }
            return written;
        }

        public ConditionFileResult WriteRows(TemplateWorkflow design, string table, Func<ProcessClassNames, string> content) =>
            SaveFiles(design).FirstOrDefault(f => f.Name == DataCode.RowsFile(table)) is { } existing
                ? new ConditionFileResult(existing.Path, null)
                : WriteProcessFile(design, ProcessCodeFolders.Saves, DataCode.RowsFile(table), content);

        public RecordCheckResult AddRowsCheck(TemplateWorkflow design, string table, string column, Func<string, string, string> check)
        {
            if (SaveFiles(design).FirstOrDefault(f => f.Name == DataCode.RowsFile(table)) is not { } rows)
                return new RecordCheckResult(false, null);
            var (text, error) = RecordCode.AddRowsCheck(File.ReadAllText(rows.Path), table, column, check);
            if (error is not null)
                return new RecordCheckResult(false, error);
            if (text is null)
                return new RecordCheckResult(false, null); // Save names the column already
            File.WriteAllText(rows.Path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: StartsWithBom(rows.Path)));
            return new RecordCheckResult(true, null);
        }

        public RecordCheckResult AddRecordCheck(TemplateWorkflow design, string table, string column, Func<string, bool, string> check)
        {
            if (SaveFiles(design).FirstOrDefault(f => f.Name == DataCode.RecordFile(table)) is not { } record)
                return new RecordCheckResult(false, null);
            var (text, error) = RecordCode.AddCheck(File.ReadAllText(record.Path), table, column, check);
            if (error is not null)
                return new RecordCheckResult(false, error);
            if (text is null)
                return new RecordCheckResult(false, null); // Save names the column already
            File.WriteAllText(record.Path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: StartsWithBom(record.Path)));
            return new RecordCheckResult(true, null);
        }

        public RecordUpgradeResult UpgradeRecord(TemplateWorkflow design, string table)
        {
            var name = DataCode.RecordFile(table);
            if (SaveFiles(design).FirstOrDefault(f => f.Name == name) is not { } record || DataCode.IsPresentRecord(record.Lines)
                || FindProcess(design.Id) is not { } process)
                return new RecordUpgradeResult(false, null);
            var kept = App.Application.Texts.Text.Of("processCode.nothingChanged");
            var recordText = File.ReadAllText(record.Path);
            var sentence = DataCode.SavesASentence(record.Lines);
            if (sentence)
            {
                var (plain, recordError) = RecordCode.Upgrade(recordText, table);
                if (recordError is not null)
                    return new RecordUpgradeResult(false, App.Application.Texts.Text.Of("processCode.upgradeRecordFailed", new { kept, file = record.Shown, error = recordError }));
                if (plain is null)
                    return new RecordUpgradeResult(false, null);
                recordText = plain;
            }
            // One row per press (2026-12-02): Open keeps the row it opened for the press.
            var (shared, shareError) = RecordCode.Share(recordText, table);
            if (shareError is not null)
                return new RecordUpgradeResult(false, App.Application.Texts.Text.Of("processCode.shareFailed", new { kept, file = record.Shown, error = shareError }));
            var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [record.Path] = shared ?? recordText };
            if (sentence)
            {
                // Every other file of the process that names the record: the table's blocks as the designer wrote them get the present
                // save line; a use of Save left that takes its answer as a sentence would not compile then - it stops everything.
                var left = new List<string>();
                foreach (var file in SourceFiles().Where(f => f.StartsWith(process.Folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(f, record.Path, StringComparison.OrdinalIgnoreCase)))
                {
                    var text = File.ReadAllText(file);
                    if (!text.Contains(name, StringComparison.Ordinal))
                        continue;
                    var next = UpgradeActionLines(StepCode.Upgrade(text, table) ?? text, table);
                    if (RecordCode.SentenceUses(next, table) is not { } uses)
                    {
                        left.Add(App.Application.Texts.Text.Of("processCode.doesNotParse", new { file = Shown(file) }));
                        continue;
                    }
                    left.AddRange(uses.Select(line => $"{Shown(file)}:{line}"));
                    if (next != text)
                        texts[file] = next;
                }
                if (left.Count > 0)
                {
                    var row = DataCode.RowVariable(table);
                    var said = new { kept, file = record.Shown, name, lines = string.Join(", ", left), save = DataCode.SaveLines(table, row).Single(), actionSave = DataCode.ActionSaveLine(table, row) };
                    return new RecordUpgradeResult(false, left.Count == 1
                        ? App.Application.Texts.Text.Of("processCode.saveUsesOne", said)
                        : App.Application.Texts.Text.Of("processCode.saveUsesMany", said));
                }
            }
            // Each step whose Post-work saves the row: its actions' own code leaves the save to it (the save line the designer wrote).
            foreach (var step in design.TemplateWorkflowSteps)
                if (FindStepCode(step.Id, exit: true) is string postWork && StepCode.SavesRow(Text(postWork, texts), step.Id, table))
                    LeaveSaveToPostWork(process, step, table, postWork, texts);
            foreach (var (path, text) in texts)
                File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: StartsWithBom(path)));
            return new RecordUpgradeResult(true, null);
        }

        // The step's actions' own code (each file binding one of them) once the step's Post-work saves the table's row: the save the
        // designer wrote there becomes the line saying the Post-work saves it (FlowCode.SavedByPostWork), into texts - only with a
        // record file that gives the two the same row in a press (brought to it here first, RecordCode.Share). A record file the
        // designer cannot bring there leaves every action as it is: each keeps saving the row itself, as before.
        private void LeaveSaveToPostWork(ProcessCode process, TemplateWorkflowStep step, string table, string postWork, Dictionary<string, string> texts)
        {
            var actions = step.TemplateWorkflowStepActions.Select(a => a.Id).ToList();
            var changed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in ActionFiles(step))
                if (FlowCode.SavedByPostWork(Text(file, texts), actions, table, FromProcess(process, postWork)) is string next)
                    changed[file] = next;
            if (changed.Count == 0)
                return;
            var record = Path.Combine(process.Folder, ProcessCodeFolders.Saves, DataCode.RecordFile(table) + ".cs");
            if (!texts.ContainsKey(record) && !File.Exists(record))
                return;
            var text = Text(record, texts);
            if (!DataCode.SharesTheRow(text.Split('\n')))
            {
                if (RecordCode.Share(text, table).Text is not string shared)
                    return;
                texts[record] = shared;
            }
            foreach (var (file, next) in changed)
                texts[file] = next;
        }

        // The grid's rows an action's code comes ready to set (FlowCode.Action's loop; SDK 1.18): the rows file's table and grid,
        // a yes/no column for the hint, and the step's Post-work that saves them - given the grid's loop, with no column yet, when
        // it has none: an action's code never saves a grid's rows, the step's Post-work does, once, after it (one press, one set of
        // rows; Error: the Post-work cannot be changed safely, nothing written). Row null: the grid is not known.
        private (FlowCode.ActionRow? Row, string? Error) GridRows(TemplateWorkflow design, TemplateWorkflowStep step, SaveFileText file)
        {
            var table = DataCode.RowsTableOf(file.Name, file.Lines)!;
            var grid = PostWorkWrites(design).FirstOrDefault(w => w.Table == table && w.Column == "Id" && w.Field is not null && DataCode.GridColumnOf(w.Field) is null)?.Field
                ?? DataCode.RowsGridOf(file.Lines);
            if (grid is null || FindProcess(design.Id) is not { } process)
                return (null, null);
            var label = design.TemplateWorkflowFields.FirstOrDefault(f => !f.Isdeleted && f.Parentfieldid is null && f.Code == grid)?.Label ?? grid;
            var post = FindStepCode(step.Id, exit: true);
            if (post is null || !StepCode.SavesRow(File.ReadAllText(post), step.Id, table))
            {
                var written = WritePostWork(design, [new PostWorkChange(step, table, null, null, Grid: new PostWorkGrid(grid, label, (_, _) => []))]);
                if (written.Error is not null)
                    return (null, App.Application.Texts.Text.Of("processCode.postWorkWouldSaveRows", new { step = step.Name, table, error = written.Error }));
                post = FindStepCode(step.Id, exit: true);
            }
            var model = CodeFiles(design).FirstOrDefault(f => f.Kind == ProcessCodeKinds.Table && f.Name == table);
            var flag = model is null ? null : FlowCode.FlagColumn(File.ReadAllText(model.Path), table);
            return (new FlowCode.ActionRow(table, false, flag, post is null ? null : FromProcess(process, post), grid), null);
        }

        // The files binding the step's actions ([Action("<id>")]), each once.
        private List<string> ActionFiles(TemplateWorkflowStep step) =>
            step.TemplateWorkflowStepActions.Select(a => FindActionCode(a.Id)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        // A file's text as about to be written (texts), else as it is on disk.
        private static string Text(string path, Dictionary<string, string> texts) =>
            texts.TryGetValue(path, out var planned) ? planned : File.ReadAllText(path);

        // A file as its process's code names it: from the process's folder, with "/" ("Steps/OnStartExit.cs").
        private static string FromProcess(ProcessCode process, string file) => Path.GetRelativePath(process.Folder, file).Replace('\\', '/');

        // An action's save line as the Flow designer wrote it for a record of the first shape (DataCode.ActionSaveLine) becomes the
        // present one, so the action's code and the record brought to the plain shape compile together; any other use stays.
        private static string UpgradeActionLines(string text, string table)
        {
            var row = DataCode.RowVariable(table);
            return text.Replace(DataCode.ActionSaveLine(table, row, savesASentence: true), DataCode.ActionSaveLine(table, row), StringComparison.Ordinal);
        }

        public IReadOnlyDictionary<Guid, string> LookupTables(TemplateWorkflow design)
        {
            var found = new Dictionary<Guid, string>();
            if (FindProcess(design.Id) is not { } process)
                return found;
            foreach (var file in SourceFiles().Where(f => f.StartsWith(process.Folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            {
                var text = File.ReadAllText(file);
                if (!text.Contains("[Lookup(", StringComparison.Ordinal))
                    continue; // no choices in it: not read by the parser
                foreach (var (field, table) in LookupCode.Tables(text))
                    found[field] = table;
            }
            return found;
        }

        public IReadOnlyDictionary<Guid, string> PersonFields(TemplateWorkflow design)
        {
            var people = new Dictionary<Guid, string>();
            var dropdowns = new HashSet<Guid>();
            if (FindProcess(design.Id) is not { } process)
                return people;
            foreach (var file in SourceFiles().Where(f => f.StartsWith(process.Folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            {
                var text = File.ReadAllText(file);
                if (text.Contains("[Lookup(", StringComparison.Ordinal))
                    dropdowns.UnionWith(LookupCode.Fields(text));
                if (text.Contains("[FieldDefault(", StringComparison.Ordinal))
                    foreach (var (field, who) in LookupCode.People(text))
                        people[field] = who;
            }
            return people.Where(p => !dropdowns.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value);
        }

        // Whether the table's record file (Saves/<Table>Record.cs) is of the first shape - its Save answers the sentence: a block
        // written for it saves that way too, so the two compile together.
        private bool SavesASentence(TemplateWorkflow design, string table) =>
            SaveFiles(design).FirstOrDefault(f => f.Name == DataCode.RecordFile(table)) is { } record && DataCode.SavesASentence(record.Lines);

        // ---- A sub-process's start forms (SDK 1.15) --------------------------------------------------

        public string? FindSubProcessCode(Guid relationId) =>
            SourceFiles().FirstOrDefault(file => File.ReadAllText(file).Contains($"[SubProcess(\"{relationId}\")]", StringComparison.OrdinalIgnoreCase));

        public ConditionFileResult WriteSubProcessCode(TemplateWorkflow design, TemplateWorkflowStep step, Guid relationId, string childName, string childForm)
        {
            if (FindSubProcessCode(relationId) is string existing)
                return new ConditionFileResult(existing, null);
            return WriteProcessFile(design, ProcessCodeFolders.SubProcesses, ProcessCodeNames.SubProcess(childName, step.Name), names => $$"""
                using App.Sdk;

                namespace {{names.Namespace}}
                {
                    public sealed partial class {{names.ClassName}}
                    {
                        /// <summary>"{{step.Name}}" starts one "{{childName}}" for each start form returned here; none returned, none start.</summary>
                        [SubProcess("{{relationId}}")] // the Id of "{{step.Name}}" starting "{{childName}}"
                        public IEnumerable<{{childForm}}> {{names.FileName}}(SubProcessRequest<{{names.FormName}}> request)
                        {
                            // Fill each start form from request.Form (this process's fields), e.g. one for each row of a table.
                            // "{{step.Name}}" waits until every one started here has finished.
                            yield return new {{childForm}}();
                        }
                    }
                }

                """);
        }

        // ---- An action's own code (the Flow designer's action panel) ---------------------------------

        public string? FindActionCode(Guid actionId) =>
            SourceFiles().FirstOrDefault(file => File.ReadAllText(file).Contains($"[Action(\"{actionId}\")]", StringComparison.OrdinalIgnoreCase));

        public ConditionFileResult WriteActionCode(TemplateWorkflow design, TemplateWorkflowStep step, TemplateWorkflowStepAction action)
        {
            if (FindActionCode(action.Id) is string existing)
                return new ConditionFileResult(existing, null);
            var (row, error) = RecordRow(design, step);
            if (error is not null)
                return new ConditionFileResult(null, error);
            return WriteProcessFile(design, ProcessCodeFolders.Saves, ProcessCodeNames.Action(step.Name, action.Actionname),
                names => FlowCode.Action(names, action.Id, step.Name, action.Actionname, row));
        }

        // This process's row an action's code comes ready to write (FlowCode.Action): the first record file in Saves/ by name -
        // with several, the developer changes the name in its two lines (the others are beside it in Saves/) -, its shape, a
        // yes/no column of its table for the hint, and the step's Post-work when it saves the row (StepCode.SavesRow): then the
        // action's code leaves the save to it, and the record file - written before 2026-12-02 - is first brought to give the two
        // the same row in a press (RecordCode.Share), or nothing is written (Error, why). A grid's rows (SDK 1.18; a rows file in
        // Saves/): when the step's Post-work saves a table's rows, or the process has no record file, the action's code comes
        // ready to set something on every grid row (FlowCode.Action's loop) and never saves them - the step's Post-work does, and
        // gets the grid's loop first when it has none (GridRows). Row null: the process has neither.
        private (FlowCode.ActionRow? Row, string? Error) RecordRow(TemplateWorkflow design, TemplateWorkflowStep step)
        {
            var postText = FindStepCode(step.Id, exit: true) is string exitFile ? File.ReadAllText(exitFile) : null;
            var rowsFiles = SaveFiles(design).Where(f => DataCode.RowsTableOf(f.Name, f.Lines) is not null).ToList();
            var records = SaveFiles(design).Where(f => DataCode.RecordTableOf(f.Name, f.Lines) is not null).ToList();
            var savedRows = rowsFiles.FirstOrDefault(f => postText is not null && StepCode.SavesRow(postText, step.Id, DataCode.RowsTableOf(f.Name, f.Lines)!));
            var savedRecord = records.FirstOrDefault(f => postText is not null && StepCode.SavesRow(postText, step.Id, DataCode.RecordTableOf(f.Name, f.Lines)!));
            if (savedRecord is null && (savedRows ?? (records.Count == 0 ? rowsFiles.FirstOrDefault() : null)) is { } rowsFile)
                return GridRows(design, step, rowsFile);
            foreach (var file in records)
            {
                if (DataCode.RecordTableOf(file.Name, file.Lines) is not string table)
                    continue;
                // The record chosen in a Dropdown (2026-12-05): opened as the steps' Post-work opens it - by the Dropdown its blocks name.
                string? opener = null;
                if (DataCode.IsOpenedRecord(file.Lines)
                    && (opener = PostWorkWrites(design).FirstOrDefault(w => w.Table == table && w.OpenedBy is not null)?.OpenedBy) is null)
                    continue;
                var model = CodeFiles(design).FirstOrDefault(f => f.Kind == ProcessCodeKinds.Table && f.Name == table);
                var flag = model is null ? null : FlowCode.FlagColumn(File.ReadAllText(model.Path), table);
                string? postWork = null;
                if (FindStepCode(step.Id, exit: true) is string post && StepCode.SavesRow(File.ReadAllText(post), step.Id, table)
                    && FindProcess(design.Id) is { } process)
                {
                    if (!DataCode.SharesTheRow(file.Lines))
                    {
                        var (shared, error) = RecordCode.Share(File.ReadAllText(file.Path), table);
                        if (shared is null)
                            return (null, App.Application.Texts.Text.Of("processCode.postWorkSavesRowShareFailed", new { step = step.Name, table, file = file.Shown, error }));
                        File.WriteAllText(file.Path, shared, new UTF8Encoding(encoderShouldEmitUTF8Identifier: StartsWithBom(file.Path)));
                    }
                    postWork = FromProcess(process, post);
                }
                return (new FlowCode.ActionRow(table, DataCode.SavesASentence(file.Lines), flag, postWork, OpenedBy: opener), null);
            }
            return (null, null);
        }

        // ---- Page files -------------------------------------------------------------------------------

        public ConditionFileResult WritePage(TemplateWorkflow design, Guid? stepId, string? stepName, string html, string? css = null)
        {
            var folder = PageFolder(design, stepId, stepName);
            var file = Path.Combine(folder, "page.html");
            File.WriteAllText(file, html.TrimEnd() + Environment.NewLine, Encoding.UTF8);
            // The designer's styles (its own block in page.css; the rest of the file is the author's).
            var style = Path.Combine(folder, "page.css");
            if (css is not null && (css.Trim().Length > 0 || File.Exists(style)))
                File.WriteAllText(style, css.TrimEnd() + Environment.NewLine, Encoding.UTF8);
            return new ConditionFileResult(file, null);
        }

        public ConditionFileResult EnsurePageFile(TemplateWorkflow design, Guid? stepId, string? stepName, string file, string fallbackHtml)
        {
            if (file is not ("page.html" or "page.css" or "page.js"))
                return new ConditionFileResult(null, App.Application.Texts.Text.Of("processCode.pageFiles"));
            var folder = PageFolder(design, stepId, stepName);
            var path = Path.Combine(folder, file);
            if (!File.Exists(path))
                File.WriteAllText(path, file switch
                {
                    "page.css" => $$"""
                        /* The style of the "{{stepName ?? design.Name}}" page. Start every rule with .bpm-page-root (the page's
                           own box), so it applies only to this page. Use the design tokens: var(--color-primary),
                           var(--space-md), var(--radius-lg)… (FrontEnd/css/tokens.css). */

                        .bpm-page-root .bpm-section-title {
                        }

                        """,
                    "page.js" => $$"""
                        // The script of the "{{stepName ?? design.Name}}" page: how the page looks and behaves, and data from the
                        // process's commands (page.command("name")). Decisions - validation, hiding data, the next step - stay
                        // in the C# code. What page offers: App.Sdk/web/bpm-page.d.ts.

                        /** @param {import("../../../../App.Sdk/web/bpm-page").BpmPage} page */
                        export default function (page) {
                        }

                        """,
                    _ => fallbackHtml
                }, Encoding.UTF8);
            return new ConditionFileResult(path, null);
        }

        public string? DeletePage(TemplateWorkflow design, Guid stepId)
        {
            if (pages.Exact(design.Id, stepId) is { } page)
                Directory.Delete(page.Folder, recursive: true);
            return null;
        }

        // The page's folder: the existing one, or a new Pages/<Name>/ with its page.config.json.
        private string PageFolder(TemplateWorkflow design, Guid? stepId, string? stepName)
        {
            if (pages.Exact(design.Id, stepId) is { } existing)
                return existing.Folder;
            var process = FindProcess(design.Id) ?? CreateProcess(design);
            var name = stepId is null ? "Default" : CodeNames.Identifier(stepName ?? "Step", "Step");
            var folder = Path.Combine(process.Folder, "Pages", name);
            for (var i = 2; Directory.Exists(folder); i++)
                folder = Path.Combine(process.Folder, "Pages", $"{name}{i}");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, PageFileStore.ConfigFile),
                new PageConfig { Process = design.Id, Step = stepId }.ToJson(), Encoding.UTF8);
            return folder;
        }

        // ---- The form data class: one file, the fields in the designer's block (2026-12-01) ----------

        public string? WriteFormData(TemplateWorkflow design, string? rowIdFor = null) =>
            WriteForm(FindProcess(design.Id) ?? CreateProcess(design), design, rowIdFor);

        // <Form>.cs with its block written from the design's fields (FormCode): a new file when there is none, otherwise
        // only the block changes. The second part the designer wrote until 2026-12-01, <Form>.g.cs, is deleted once its
        // fields are in the block; a file that cannot be written safely leaves both as they are. Null when written. The grids
        // whose row class has [RowId] keep it, and rowIdFor (a grid's code) gets it (SDK 1.18).
        private static string? WriteForm(ProcessCode process, TemplateWorkflow design, string? rowIdFor = null)
        {
            var file = FormFile(process);
            var oldPart = OldFormPart(process);
            var exists = File.Exists(file);
            var text = exists ? File.ReadAllText(file) : FormCode.NewFile(process.Namespace, process.FormName, design.Name);
            var rowIds = new HashSet<string>(FormCode.RowIdGrids(text, process.FormName));
            if (rowIdFor is not null)
                rowIds.Add(rowIdFor);
            var (written, error) = FormCode.Write(text, process.FormName, FormCode.Members(design.TemplateWorkflowFields, rowIds));
            if (written is null)
                return File.Exists(oldPart)
                    ? App.Application.Texts.Text.Of("processCode.formFilesLeft", new { error, file = Path.GetFileName(file), part = Path.GetFileName(oldPart) })
                    : App.Application.Texts.Text.Of("processCode.formFileLeft", new { error, file = Path.GetFileName(file) });
            if (!exists || written != text)
                File.WriteAllText(file, written, new UTF8Encoding(encoderShouldEmitUTF8Identifier: !exists || StartsWithBom(file)));
            if (File.Exists(oldPart))
                File.Delete(oldPart);
            return null;
        }

        // The form class's file, and the second part of it the designer wrote until 2026-12-01 (merged into the file and
        // deleted at the designer's next write of the fields).
        private static string FormFile(ProcessCode process) => Path.Combine(process.Folder, $"{process.FormName}.cs");

        private static string OldFormPart(ProcessCode process) => Path.Combine(process.Folder, $"{process.FormName}.g.cs");

        private static bool IsFormFile(ProcessCode process, string file) =>
            string.Equals(file, FormFile(process), StringComparison.OrdinalIgnoreCase) || string.Equals(file, OldFormPart(process), StringComparison.OrdinalIgnoreCase);

        // A file is written back with the byte order mark it had (only the block may change).
        private static bool StartsWithBom(string file) => File.ReadAllBytes(file).AsSpan().StartsWith(Encoding.UTF8.Preamble);

        // ---- The process's own files -------------------------------------------------------------

        private sealed record ProcessCode(string File, string Folder, string Namespace, string ClassName, string FormName, bool IsPartial);

        private ProcessCode? FindProcess(Guid templateId)
        {
            foreach (var file in SourceFiles())
            {
                var text = File.ReadAllText(file);
                if (!text.Contains($"[Process(\"{templateId}\")]", StringComparison.OrdinalIgnoreCase))
                    continue;
                var declaration = ClassPattern().Match(text);
                var space = NamespacePattern().Match(text);
                if (!declaration.Success || !space.Success)
                    continue;
                return new ProcessCode(file, Path.GetDirectoryName(file)!, space.Groups[1].Value,
                    declaration.Groups[2].Value, declaration.Groups[3].Value, declaration.Groups[1].Value.Contains("partial"));
            }
            return null;
        }

        private ProcessCode CreateProcess(TemplateWorkflow design)
        {
            var name = CodeNames.Identifier(design.Name, "Process");
            var folderName = name;
            for (var i = 2; Directory.Exists(Path.Combine(root, folderName)); i++)
                folderName = $"{name}{i}";
            var folder = Path.Combine(root, folderName);
            Directory.CreateDirectory(folder);

            var space = $"App.Processes.{folderName}";
            var className = $"{folderName}Process";
            var formName = $"{folderName}FormData";
            var processFile = Path.Combine(folder, $"{className}.cs");
            var process = new ProcessCode(processFile, folder, space, className, formName, true);

            WriteForm(process, design); // a new file: its block holds the fields the design has

            File.WriteAllText(processFile, $$"""
                using App.Sdk;

                namespace {{space}}
                {
                    /// <summary>The code of the "{{design.Name}}" process; the other files in this folder add to this class.</summary>
                    [Process("{{design.Id}}")]
                    public sealed partial class {{className}} : ProcessDefinition<{{formName}}>
                    {
                    }
                }

                """, Encoding.UTF8);

            return process;
        }

        // ---- The process's code (the page designer's "Open file" menu and Code section): its files, commands, field code ----

        public IReadOnlyList<ProcessCodeFile> CodeFiles(TemplateWorkflow design)
        {
            if (FindProcess(design.Id) is not { } process)
                return [];
            var files = new List<ProcessCodeFile>();
            var form = FormFile(process); // "Form data": the one file, the fields in it
            if (File.Exists(form))
                files.Add(new ProcessCodeFile(ProcessCodeKinds.FormData, process.FormName, form));
            files.Add(new ProcessCodeFile(ProcessCodeKinds.Process, process.ClassName, process.File));
            foreach (var file in SourceFiles().Where(f => f.StartsWith(process.Folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            {
                var text = File.ReadAllText(file);
                foreach (Match member in MemberPattern().Matches(text))
                    files.Add(new ProcessCodeFile(member.Groups[1].Value, member.Groups[2].Value, file));
                foreach (Match table in TablePattern().Matches(text))
                    files.Add(new ProcessCodeFile(ProcessCodeKinds.Table, table.Groups[1].Value, file));
            }
            return files;
        }

        public ConditionFileResult WriteProcessFile(TemplateWorkflow design, string folder, string name, Func<ProcessClassNames, string> content)
        {
            var process = FindProcess(design.Id) ?? CreateProcess(design);
            if (!process.IsPartial)
                return new ConditionFileResult(null, App.Application.Texts.Text.Of("processCode.makePartial", new { className = process.ClassName, file = Path.GetFileName(process.File) }));
            var directory = Path.Combine(process.Folder, folder);
            Directory.CreateDirectory(directory);
            var file = Unique(directory, name);
            var names = new ProcessClassNames(process.Namespace, process.ClassName, process.FormName, Path.GetFileNameWithoutExtension(file));
            File.WriteAllText(file, content(names), Encoding.UTF8);
            return new ConditionFileResult(file, null);
        }

        public IReadOnlyList<CodeLocation> FieldLocations(TemplateWorkflow design, Guid fieldId, string code, string? pageFolder)
        {
            var found = new List<CodeLocation>();
            if (FindProcess(design.Id) is { } process)
            {
                // Each line of a step's Post-work that writes it into this process's row.
                var writes = PostWorkWrites(design).Where(w => w.Field == code).ToList();
                found.AddRange(writes.Select(w => new CodeLocation("Write", w.Path, w.Shown, w.Line)));
                var prefix = process.Folder + Path.DirectorySeparatorChar;
                var saves = Path.Combine(process.Folder, ProcessCodeFolders.Saves) + Path.DirectorySeparatorChar;
                var named = new Regex($@"\b[Ff]orm\.{Regex.Escape(code)}\b"); // request.Form.X, or a record's form.X
                foreach (var file in SourceFiles())
                {
                    var own = file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
                    var text = File.ReadAllText(file);
                    // A button whose Fill names it: of any process, starting this one; or this process's own, filled from it.
                    foreach (var line in FillLines(text, process.ClassName, code, own))
                        found.Add(new CodeLocation("Code", file, Shown(file), line));
                    if (!own)
                        continue;
                    var lines = File.ReadAllLines(file);
                    for (var i = 0; i < lines.Length; i++)
                    {
                        var line = lines[i];
                        if (line.Contains($"[Lookup(\"{fieldId}\"", StringComparison.OrdinalIgnoreCase))
                            found.Add(new CodeLocation("Choices", file, Shown(file), i + 2));
                        else if (line.Contains($"[FieldDefault(\"{fieldId}\"", StringComparison.OrdinalIgnoreCase))
                            found.Add(new CodeLocation("Value", file, Shown(file), i + 2));
                        else if (IsFormFile(process, file) && line.Contains($"[Field(\"{fieldId}\")]", StringComparison.OrdinalIgnoreCase))
                            found.Add(new CodeLocation("Form property", file, Shown(file), i + 2)); // the property, under its [Field]
                    }
                    // The first line of the file that names its form property (request.Form.X, form.X) other than a Post-work line
                    // writing it (listed above): in Saves/ the line that writes it to a table, elsewhere the developer's code. The
                    // form class itself is the property above.
                    var uses = IsFormFile(process, file) ? -1 : Enumerable.Range(0, lines.Length).FirstOrDefault(i => named.IsMatch(lines[i])
                        && !writes.Any(w => string.Equals(w.Path, file, StringComparison.OrdinalIgnoreCase) && w.Line == i + 1), -1);
                    if (uses >= 0 && !found.Any(f => f.Kind == "Code" && f.Path == file && f.Line == uses + 1))
                        found.Add(new CodeLocation(file.StartsWith(saves, StringComparison.OrdinalIgnoreCase) ? "Write" : "Code", file, Shown(file), uses + 1));
                }
            }
            found.AddRange(PagePlaces(design.Id, code, pageFolder));
            return found;
        }

        // The lines (1-based) of a [RowAction] / [StartButton] in the text whose Fill ("Field=Source" pairs, by property name)
        // names the field: a button of any process that starts this one (className) with it filled - the pair's field, or a
        // table's ("Table.Column") -, or, in this process's own files, a [StartButton] filled from it (the pair's source). A Fill
        // the catalog cannot read makes the process holding the button unavailable; read here as written, not a Fill built in
        // code.
        private static IEnumerable<int> FillLines(string text, string className, string code, bool own)
        {
            if (!text.Contains("Fill", StringComparison.Ordinal))
                yield break;
            foreach (Match button in FillButton().Matches(text))
            {
                var pairs = button.Groups["fill"].Value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(pair => pair.Split('=', 2, StringSplitOptions.TrimEntries)).ToList();
                var fills = button.Groups["target"].Value == className && pairs.Any(p => p[0].Split('.', 2)[0].Trim() == code);
                var from = own && button.Groups["kind"].Value == "StartButton" && pairs.Any(p => p.Length == 2 && p[1] == code);
                if (fills || from)
                    yield return text.AsSpan(0, button.Groups["fill"].Index).Count('\n') + 1;
            }
        }

        // The field on the process's pages (in this writer's folder): the page given first - its page.html, page.css and page.js
        // listed whenever they exist, as Go to code always did - then each other page (the shared one, a step's own) only where
        // the field shows up: its element ("Page"), its element's rule in the designer's block of page.css ("Style"), the first
        // page.js line holding its code as a string - page.field("X") - ("Script"), and the first page.css line outside the
        // designer's block naming it - [name="X"] - ("Code": the author's). A name put together in page.js is not found.
        private IEnumerable<CodeLocation> PagePlaces(Guid processId, string code, string? pageFolder)
        {
            static bool Same(string a, string b) => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
            var others = PageFileStore.Under(root).Where(p => p.Config.Process == processId).Select(p => p.Folder)
                .Where(f => pageFolder is null || !Same(f, pageFolder)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
            var element = new Regex($@"<bpm-field\b[^>]*\bname\s*=\s*[""']{Regex.Escape(code)}[""']", RegexOptions.IgnoreCase);
            var quoted = new Regex($@"[""'`]{Regex.Escape(code)}[""'`]", RegexOptions.IgnoreCase); // as page.field() compares
            var unquoted = new Regex($@"=\s*{Regex.Escape(code)}\s*\]", RegexOptions.IgnoreCase);
            IEnumerable<string> folders = pageFolder is null ? others : others.Prepend(pageFolder);
            foreach (var folder in folders)
            {
                var edited = pageFolder is not null && Same(folder, pageFolder);
                var ids = new List<string>();
                var html = Path.Combine(folder, "page.html");
                if (File.Exists(html))
                {
                    var at = Array.FindIndex(File.ReadAllLines(html), l => element.IsMatch(l));
                    if (at >= 0 || edited)
                        yield return new CodeLocation("Page", html, Shown(html), at < 0 ? null : at + 1);
                    ids.AddRange(PageHtml.StyleIds(File.ReadAllText(html), code));
                }
                var script = Path.Combine(folder, "page.js");
                if (File.Exists(script) && Array.FindIndex(File.ReadAllLines(script), l => quoted.IsMatch(l)) is var used and >= 0)
                    yield return new CodeLocation("Script", script, Shown(script), used + 1);
                var style = Path.Combine(folder, "page.css");
                if (!File.Exists(style))
                    continue;
                var lines = File.ReadAllLines(style);
                var block = PageCss.Block(lines);
                bool InBlock(int i) => block is { } b && i >= b.Begin && i <= b.End;
                var rule = Enumerable.Range(0, lines.Length)
                    .FirstOrDefault(i => InBlock(i) && ids.Any(id => lines[i].Contains(PageCss.Selector(id), StringComparison.Ordinal)), -1);
                if (rule >= 0 || edited)
                    yield return new CodeLocation("Style", style, Shown(style), rule < 0 ? null : rule + 1);
                var author = Enumerable.Range(0, lines.Length)
                    .FirstOrDefault(i => !InBlock(i) && (quoted.IsMatch(lines[i]) || unquoted.IsMatch(lines[i])), -1);
                if (author >= 0)
                    yield return new CodeLocation("Code", style, Shown(style), author + 1);
            }
        }

        public bool IsProcessFile(string path)
        {
            var full = Path.GetFullPath(path);
            return full.StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && File.Exists(full);
        }

        public string? ReadProcessFile(string path) => IsProcessFile(path) ? File.ReadAllText(path) : null;

        public bool ReplaceProcessFile(string path, string was, string now)
        {
            if (ReadProcessFile(path) != was)
                return false;
            Rewrite(path, now);
            return true;
        }

        // ---- Another process's tables (2026-12-06): who uses them ---------------------------------------

        public IReadOnlyDictionary<string, IReadOnlyList<Guid>> TableUsers(Guid owner, string space, IReadOnlyCollection<string> tables)
        {
            var found = tables.ToDictionary(t => t, _ => new List<Guid>(), StringComparer.Ordinal);
            if (found.Count == 0)
                return found.ToDictionary(f => f.Key, f => (IReadOnlyList<Guid>)f.Value);
            var texts = SourceFiles().ToDictionary(f => f, File.ReadAllText, StringComparer.OrdinalIgnoreCase);
            // Each process's folder: where its [Process("<Id>")] class is; a file is the process's whose folder holds it (the deepest).
            var folders = texts.SelectMany(t => ProcessIdPattern().Matches(t.Value).Select(m => (Folder: Path.GetDirectoryName(t.Key)! + Path.DirectorySeparatorChar,
                    Id: Guid.TryParse(m.Groups[1].Value, out var id) ? id : Guid.Empty)))
                .Where(f => f.Id != Guid.Empty)
                .ToList();
            foreach (var (file, text) in texts)
            {
                var holding = folders.Where(f => file.StartsWith(f.Folder, StringComparison.OrdinalIgnoreCase)).ToList();
                // The owner's own folder is never read (a process beside it in that folder has its tables as its own).
                if (holding.Count == 0 || holding.Any(f => f.Id == owner) || !found.Keys.Any(t => text.Contains(t, StringComparison.Ordinal)))
                    continue;
                var user = holding.MaxBy(f => f.Folder.Length).Id;
                foreach (var table in ModelUses.Named(text, space, found.Keys))
                    if (!found[table].Contains(user))
                        found[table].Add(user);
            }
            return found.ToDictionary(f => f.Key, f => (IReadOnlyList<Guid>)f.Value);
        }

        public IReadOnlyList<string> DeleteFieldCode(TemplateWorkflow design, Guid fieldId, string? code)
        {
            if (FindProcess(design.Id) is not { } process)
                return [];
            var prefix = process.Folder + Path.DirectorySeparatorChar;
            var fields = Path.Combine(process.Folder, ProcessCodeFolders.Fields) + Path.DirectorySeparatorChar;
            var changed = new List<string>();
            // Never the form class's file, nor a file some tool generated (*.g.cs): neither is a field's own.
            foreach (var file in SourceFiles().Where(f => f.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && !IsFormFile(process, f) && !f.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)).ToList())
            {
                var text = File.ReadAllText(file);
                var bindings = BindingPattern().Matches(text);
                var onlyThisField = bindings.Count > 0 && bindings.All(b =>
                    b.Groups[1].Value is "Lookup" or "FieldDefault" && Guid.TryParse(b.Groups[2].Value, out var id) && id == fieldId);
                if (onlyThisField)
                    File.Delete(file);
                // Another Dropdown's choices filling it: the line the designer wrote goes, while it is as written.
                else if (code is not null && file.StartsWith(fields, StringComparison.OrdinalIgnoreCase) && DataCode.WithoutFill(text, code) is string kept)
                    Rewrite(file, kept);
                else
                    continue;
                changed.Add(file[prefix.Length..].Replace('\\', '/'));
            }
            return changed;
        }

        public IReadOnlyList<string> DeleteFieldFromPages(TemplateWorkflow design, string code)
        {
            var changed = new List<string>();
            foreach (var page in PageFileStore.Under(root).Where(p => p.Config.Process == design.Id && p.Html is not null).ToList())
            {
                var (html, ids) = PageHtml.WithoutField(page.Html!, code);
                if (html == page.Html)
                    continue;
                var htmlFile = Path.Combine(page.Folder, "page.html");
                Rewrite(htmlFile, html);
                changed.Add(Shown(htmlFile));
                // Its elements' rules in the designer's block - not one another element of the page still carries.
                var gone = ids.Where(id => !PageHtml.HasStyleId(html, id)).ToList();
                var cssFile = Path.Combine(page.Folder, "page.css");
                if (gone.Count == 0 || !File.Exists(cssFile))
                    continue;
                var css = File.ReadAllText(cssFile);
                var kept = PageCss.WithoutRules(css, gone);
                if (kept == css)
                    continue;
                Rewrite(cssFile, kept);
                changed.Add(Shown(cssFile));
            }
            return changed;
        }

        // A file written back with only the change: its byte order mark (and, in the text, its line ends) as they were.
        private static void Rewrite(string path, string text) =>
            File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: StartsWithBom(path)));

        public ConditionFileResult EnsureProcessFile(TemplateWorkflow design, string kind)
        {
            var process = FindProcess(design.Id) ?? CreateProcess(design);
            switch (kind)
            {
                case ProcessCodeKinds.Process:
                    return new ConditionFileResult(process.File, null);
                case ProcessCodeKinds.FormData:
                    // The one file, holding the fields: written when it is missing, and an old <Form>.g.cs part merged into
                    // it first - as the designer's next write of the fields would. One it cannot merge opens as it is.
                    var form = FormFile(process);
                    var problem = File.Exists(form) && !File.Exists(OldFormPart(process)) ? null : WriteForm(process, design);
                    return File.Exists(form)
                        ? new ConditionFileResult(form, null)
                        : new ConditionFileResult(null, problem ?? App.Application.Texts.Text.Of("processCode.couldNotWrite", new { file = Path.GetFileName(form) }));
                default:
                    return new ConditionFileResult(null, App.Application.Texts.Text.Of("processCode.openFormOrClass"));
            }
        }

        public ConditionFileResult WriteOrExtend(TemplateWorkflow design, string folder, string name, Func<ProcessClassNames, string> content, string marker, string line)
        {
            var process = FindProcess(design.Id) ?? CreateProcess(design);
            if (!process.IsPartial)
                return new ConditionFileResult(null, App.Application.Texts.Text.Of("processCode.makePartial", new { className = process.ClassName, file = Path.GetFileName(process.File) }));
            var directory = Path.Combine(process.Folder, folder);
            var file = Path.Combine(directory, $"{name}.cs");
            if (File.Exists(file))
            {
                var lines = File.ReadAllLines(file).ToList();
                var at = lines.FindIndex(l => l.Contains(marker, StringComparison.Ordinal));
                if (at < 0)
                    return new ConditionFileResult(file, App.Application.Texts.Text.Of("processCode.markerGone", new { file = Path.GetFileName(file), marker }));
                var indent = new string(lines[at].TakeWhile(char.IsWhiteSpace).ToArray());
                lines.InsertRange(at, line.Split('\n').Select(part => indent + part.TrimEnd('\r')));
                File.WriteAllLines(file, lines, Encoding.UTF8);
                return new ConditionFileResult(file, null);
            }
            Directory.CreateDirectory(directory);
            File.WriteAllText(file, content(new ProcessClassNames(process.Namespace, process.ClassName, process.FormName, name)), Encoding.UTF8);
            return new ConditionFileResult(file, null);
        }

        public IReadOnlyList<SaveFileText> SaveFiles(TemplateWorkflow design)
        {
            if (FindProcess(design.Id) is not { } process)
                return [];
            var folder = Path.Combine(process.Folder, ProcessCodeFolders.Saves);
            return Directory.Exists(folder)
                ? Directory.EnumerateFiles(folder, "*.cs", SearchOption.TopDirectoryOnly)
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                    .Select(f => new SaveFileText(Path.GetFileNameWithoutExtension(f), f, Path.GetRelativePath(root, f).Replace('\\', '/'), File.ReadAllLines(f)))
                    .ToList()
                : [];
        }

        public int RemoveLines(string path, IReadOnlyCollection<string> lines)
        {
            if (lines.Count == 0 || !IsProcessFile(path))
                return 0;
            var all = File.ReadAllLines(path).ToList();
            var removed = all.RemoveAll(l => lines.Contains(l.Trim()));
            if (removed > 0)
                File.WriteAllLines(path, all, Encoding.UTF8); // as WriteOrExtend writes it
            return removed;
        }

        public TableCodeResult EditTableCode(TemplateWorkflow design, TableCodeEdit edit, bool write)
        {
            if (FindProcess(design.Id) is not { } process
                || CodeFiles(design).FirstOrDefault(f => f.Kind == ProcessCodeKinds.Table && f.Name == edit.Model) is not { } file)
                return new TableCodeResult(App.Application.Texts.Text.Of("pageDesigner.classNotInFolder", new { table = edit.Model }), [], []);
            // The class: its properties changed, then the new ones added.
            var before = File.ReadAllText(file.Path);
            var (changed, error) = ModelCode.Edit(before, edit.Model, edit.Properties);
            if (changed is not null)
                (changed, error) = ModelCode.AddProperties(changed, edit.Model, edit.Added);
            if (changed is null)
                return new TableCodeResult(error, [], []);
            var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [file.Path] = changed };
            // The designer's lines, each still as it wrote it (with the file's own indentation and line ends).
            foreach (var group in edit.Lines.GroupBy(l => l.Path, StringComparer.OrdinalIgnoreCase))
            {
                if (!IsProcessFile(group.Key))
                    return new TableCodeResult(App.Application.Texts.Text.Of("processCode.notProcessFile", new { file = Shown(group.Key) }), [], []);
                var text = texts.TryGetValue(group.Key, out var planned) ? planned : File.ReadAllText(group.Key);
                var lines = Regex.Split(text, @"(?<=\n)").ToList(); // each with its line end
                foreach (var line in group.OrderByDescending(l => l.Line))
                {
                    if (line.Line < 1 || line.Line > lines.Count || lines[line.Line - 1].Trim() != line.Was)
                        return new TableCodeResult(App.Application.Texts.Text.Of("processCode.lineChanged", new { place = $"{Shown(group.Key)}:{line.Line}" }), [], []);
                    var old = lines[line.Line - 1];
                    if (line.Now is null)
                        lines.RemoveAt(line.Line - 1);
                    else
                        lines[line.Line - 1] = old[..(old.Length - old.TrimStart().Length)] + line.Now + old[old.TrimEnd().Length..];
                }
                texts[group.Key] = string.Concat(lines);
            }
            // Every other line that names what is renamed or removed: the developer's to change.
            var handled = edit.Lines.Select(l => (l.Path, l.Line)).Concat(edit.Handled).ToHashSet();
            var uses = ModelUses.Find(SourceFiles().ToList(), file.Path, edit.Model, edit.UsesOf)
                .Where(u => !handled.Any(h => string.Equals(h.Path, u.Path, StringComparison.OrdinalIgnoreCase) && h.Line == u.Line))
                .Select(u => $"{Shown(u.Path)}:{u.Line}")
                .ToList();
            // The migration: one file per database, the next number of the process's migrations.
            var folder = Path.Combine(process.Folder, "Migrations");
            var migration = new List<string>();
            if (edit.MigrationName is string name && edit.Migration.Count > 0)
            {
                var next = (Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.sql") : Enumerable.Empty<string>())
                    .Select(f => int.TryParse(Path.GetFileName(f).Split('_')[0], out var n) ? n : 0)
                    .DefaultIfEmpty(0).Max() + 1;
                migration.AddRange(edit.Migration.Keys.Select(engine => Path.Combine(folder, $"{next:0000}_{name}.{engine.ToLowerInvariant()}.sql")));
            }
            var written = texts.Keys.Concat(migration).Select(Shown).ToList();
            if (!write)
                return new TableCodeResult(null, uses, written);
            // The class first: a compile in between finds the migration with its class, never before it.
            foreach (var (path, text) in texts)
                File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: StartsWithBom(path)));
            if (migration.Count > 0)
                Directory.CreateDirectory(folder);
            foreach (var (path, engine) in migration.Zip(edit.Migration.Keys))
                File.WriteAllText(path, edit.Migration[engine], new UTF8Encoding(false));
            return new TableCodeResult(null, uses, written);
        }

        // ---- Helpers ----------------------------------------------------------------------------

        private IEnumerable<string> SourceFiles() =>
            Directory.Exists(root)
                ? Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                    .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                             && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
                : [];

        // A file name not taken in the folder (nor by a file about to be written: planned).
        private static string Unique(string folder, string name, IEnumerable<string>? planned = null)
        {
            var taken = (planned ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var file = Path.Combine(folder, $"{name}.cs");
            for (var i = 2; File.Exists(file) || taken.Contains(file); i++)
                file = Path.Combine(folder, $"{name}{i}.cs");
            return file;
        }

        // A file as the designer shows it: from the process-code root, with "/".
        private string Shown(string file) => Path.GetRelativePath(root, file).Replace('\\', '/');

        [GeneratedRegex(@"((?:\w+\s+)*)class\s+(\w+)\s*:\s*ProcessDefinition<\s*(\w+)\s*>")]
        private static partial Regex ClassPattern();

        [GeneratedRegex(@"namespace\s+([\w.]+)")]
        private static partial Regex NamespacePattern();

        [GeneratedRegex(@"\[(Command|Lookup|FieldDefault|StepEnter|StepExit)\(\s*""([^""]+)""[^\]]*\]")]
        private static partial Regex MemberPattern();

        // A [DataModel] class (a process table): the attribute (maybe with others), then its class name.
        [GeneratedRegex(@"\[DataModel\(\s*""[^""]+""\s*\)[^\]]*\](?:\s*\[[^\]]*\])*\s*public\s+(?:sealed\s+|partial\s+)*class\s+(\w+)")]
        private static partial Regex TablePattern();

        // A process class's [Process("<Id>")] (FindProcess's literal, with its Id).
        [GeneratedRegex(@"\[Process\(\s*""([^""]+)""\s*\)\]")]
        private static partial Regex ProcessIdPattern();

        // A [RowAction] / [StartButton] with its target process's class (typeof, maybe qualified) and its Fill.
        [GeneratedRegex(@"\[\s*(?<kind>RowAction|StartButton)\s*\(\s*typeof\s*\(\s*(?:[\w.:]+\.)?(?<target>\w+)\s*\)[^\]]*?\bFill\s*=\s*""(?<fill>[^""]*)""")]
        private static partial Regex FillButton();

        // Every attribute that binds code to the process (what a file must hold nothing else of to be a field's own).
        [GeneratedRegex(@"\[(Command|Lookup|FieldDefault|Transition|Action|Process|DataModel|Defaults|FieldStates|Validate)\b(?:\(\s*""([^""]*)"")?")]
        private static partial Regex BindingPattern();
    }
}
