using App.Application.Features.PageDesigner;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using System.Text;
using System.Text.RegularExpressions;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// A step's Post-work ([StepExit("step-guid")]) as the page designer reads and changes it for this process's row of a table
    /// (owner's decision 2026-12-01; DataCode.PostWorkBlock): each table's block - what it does in a comment, the line that opens
    /// the row, a line per field (or ready value) written on this step, the table's "// bpm:fields &lt;Table&gt;" line, the save - lives in the
    /// step's method among the developer's own code, after an empty line. The method, the block's lines and the returns are found
    /// by the C# parser, not by searching text, so a comment, a string or another method never misleads it (as FormCode and
    /// ModelCode). It adds a field's line above the table's marker, or the whole block before the method's closing
    /// "return StepResult.Continue();" - and refuses what it cannot do safely (code that does not parse, an early "return" that
    /// would skip the block...), answering the lines to add by hand, never a half-written text. Nothing else in the text
    /// changes, its line ends included. Blocks of the first shape (2026-12-01, before the block was made plain: the open line
    /// with a comment, Save answering a sentence the block refused with) are read, extended and taken out the same way, and
    /// brought to the present shape with a new record file (Upgrade).
    /// </summary>
    public static class StepCode
    {
        /// <summary>
        /// A line of a table's block that writes a column: the step, the table, the column, what writes it - a field (its code) or a
        /// ready value (Value: ReadyValues, Field null) -, the line (1-based) and its text (trimmed).
        /// </summary>
        public sealed record Write(Guid StepId, string Table, string Column, string? Field, int Line, string? Value = null, string? Text = null,
            string? OpenedBy = null);

        // A table's block in a step's method: its row's name, the line that opens it and the marker's line (0-based); Loop: a grid's
        // rows (SDK 1.18) - the block is inside its loop; Opener (2026-12-05): the Dropdown whose chosen record it opens (its code,
        // from "<Table>Record.Open(request.Context, request.Form.<Dropdown>)"), null: this process's row.
        private sealed record Block(string Table, string Row, int Open, int Marker, Loop? Loop = null, string? Opener = null);

        // A grid's loop around a table's block (DataCode.RowsBlock): the grid's form property, the name of its row, the statement.
        private sealed record Loop(string Grid, string GridRow, ForEachStatementSyntax Statement);

        /// <summary>
        /// What the text's [StepExit] methods write into this process's rows - the fields and the ready values - as the designer
        /// writes the lines. A grid's loop (SDK 1.18): the grid on the table's Id (Field: the grid's code; Line: the line that opens
        /// the table row), and each of its columns' lines (Field: "&lt;Grid&gt;.&lt;Column&gt;", DataCode.GridColumn).
        /// </summary>
        public static IReadOnlyList<Write> Writes(string text)
        {
            var tree = CSharpSyntaxTree.ParseText(text);
            var lines = tree.GetText().Lines;
            var found = new List<Write>();
            foreach (var method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (StepOf(method) is not Guid step || method.Body is not { } body)
                    continue;
                foreach (var block in BlocksOf(body, lines))
                {
                    if (block.Loop is { } loop)
                        found.Add(new Write(step, block.Table, "Id", loop.Grid, block.Open + 1, null, lines[block.Open].ToString().Trim()));
                    for (var i = block.Open + 1; i < block.Marker; i++)
                    {
                        var line = lines[i].ToString().Trim();
                        if (block.Loop is { } gridLoop)
                        {
                            if (DataCode.GridBindingOf(line, block.Row, gridLoop.GridRow) is { } cell)
                                found.Add(new Write(step, block.Table, cell.Column, DataCode.GridColumn(gridLoop.Grid, cell.Field), i + 1, null, line));
                        }
                        else if (DataCode.BindingOf(line, block.Row) is { } binding)
                            found.Add(new Write(step, block.Table, binding.Column, binding.Field, i + 1, null, line, block.Opener));
                        if (DataCode.ValueOf(line, block.Row) is { } ready)
                            found.Add(new Write(step, block.Table, ready.Column, null, i + 1, ready.Value, line, block.Opener));
                    }
                }
            }
            return found;
        }

        /// <summary>
        /// The text with a field's lines added to the table's block in the step's [StepExit] method: above the table's marker
        /// when the block is there (lines: given the row's name in it), else the whole block, after an empty line, before the
        /// method's closing "return StepResult.Continue();" - the row and Save's answer named so that the method has no other use
        /// of the names. savesASentence: the table's record file is of the first shape (DataCode.SavesASentence) - a new block
        /// saves the way it did then, so the two compile together. Error (and no text): what it cannot do safely, with the lines
        /// to add by hand. opened (2026-12-05): a new block opens the record chosen in that Dropdown (DataCode.PostWorkBlock).
        /// </summary>
        public static (string? Text, string? Error) Add(string text, Guid stepId, string table, Func<string, IReadOnlyList<string>> lines,
            bool savesASentence = false, OpenedBy? opened = null)
        {
            var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            string ByHand(IEnumerable<string> code) => (code.Count() == 1 ? App.Application.Texts.Text.Of("processCode.addThisLine") : App.Application.Texts.Text.Of("processCode.addTheseLines")) + newLine
                + string.Join(newLine, code);
            var whole = () => DataCode.PostWorkBlock(table, DataCode.RowVariable(table), lines(DataCode.RowVariable(table)), savesASentence, opened: opened);
            var tree = CSharpSyntaxTree.ParseText(text);
            var root = tree.GetRoot();
            if (root.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } broken)
                return (null, App.Application.Texts.Text.Of("processCode.doesNotParseFixFirst", new { line = broken.Location.GetLineSpan().StartLinePosition.Line + 1, message = broken.GetMessage(), byHand = ByHand(whole()) }));
            var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Where(m => StepOf(m) == stepId).ToList();
            if (methods.Count != 1)
                return (null, (methods.Count == 0 ? App.Application.Texts.Text.Of("processCode.stepExitNotFound") : App.Application.Texts.Text.Of("processCode.twoStepExits"))
                    + $"; {ByHand(whole())}");
            var method = methods[0];
            var name = method.Identifier.ValueText;
            if (method.Body is not { } body)
                return (null, App.Application.Texts.Text.Of("processCode.oneExpression", new { name, byHand = ByHand(whole()) }));

            var markers = Markers(body, table);
            if (markers.Count > 1)
                return (null, App.Application.Texts.Text.Of("processCode.markerTwice", new { name, marker = DataCode.PostWorkMarker(table), byHand = ByHand(whole()) }));
            if (markers.Count == 1)
            {
                // The block is there: the field's lines go above its marker, with the marker's indentation.
                var marker = markers[0];
                var plainOpen = opened is null ? DataCode.OpenLine(table, DataCode.RowVariable(table)) : opened.OpenLine(table, DataCode.RowVariable(table));
                if (OpenOf(body, table, marker.SpanStart, rows: false) is not { } open)
                    return (null, App.Application.Texts.Text.Of("processCode.noLongerOpensRow", new { name, table, open = plainOpen, marker = DataCode.PostWorkMarker(table), byHand = ByHand(lines(DataCode.RowVariable(table))) }));
                var added = lines(open.Row);
                if (!OnItsOwnLine(text, marker.SpanStart))
                    return (null, App.Application.Texts.Text.Of("processCode.markerNotOwnLine", new { marker = DataCode.PostWorkMarker(table), name, byHand = ByHand(added) }));
                var at = LineStart(text, marker.SpanStart);
                return (text.Insert(at, Indented(added, text[at..marker.SpanStart], newLine)), null);
            }

            // A new block, before the method's last statement, its "return StepResult.Continue();": a return before it would skip
            // the block, unless it refuses (a refusal keeps nothing anyway). An empty line sets it apart from the code above it.
            var used = Identifiers(method);
            var row = FreeName(used, DataCode.RowVariable(table), savesASentence ? "Problem" : null);
            var block = DataCode.PostWorkBlock(table, row, lines(row), savesASentence, FreeName(used, DataCode.NotSavedName), opened);
            var hand = App.Application.Texts.Text.Of("processCode.addLinesWhereWorkIsDone") + newLine + string.Join(newLine, block);
            if (body.Statements.LastOrDefault() is not ReturnStatementSyntax last || !Calls(last.Expression, "Continue")
                || !OnItsOwnLine(text, last.SpanStart))
                return (null, App.Application.Texts.Text.Of("processCode.doesNotEndWithContinue", new { name, hand }));
            if (Returns(body).FirstOrDefault(r => r != last && !Calls(r.Expression, "Reject") && !ReturnsSavesAnswer(r)) is { } early)
                return (null, App.Application.Texts.Text.Of("processCode.returnsEarly", new { name, line = early.GetLocation().GetLineSpan().StartLinePosition.Line + 1, hand }));
            var start = LineStart(text, last.SpanStart);
            return (text.Insert(start, Indented(["", .. block], text[start..last.SpanStart], newLine)), null);
        }

        /// <summary>
        /// The text with a grid's rows written to the table in the step's [StepExit] method (SDK 1.18; DataCode.RowsBlock): the
        /// columns' lines above the table's marker when the grid's loop is there (lines: given the table row's name and the grid
        /// row's in it), else the whole loop, after an empty line, before the method's closing "return StepResult.Continue();" -
        /// its names (the table row, the grid row, the number, Save's answer) ones the method has no other use of. The same
        /// refusals as Add (Error, no text: what it cannot do safely, with the lines to add by hand).
        /// </summary>
        public static (string? Text, string? Error) AddRows(string text, Guid stepId, string table, string grid, string gridLabel,
            Func<string, string, IReadOnlyList<string>> lines)
        {
            var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            string ByHand(IEnumerable<string> code) => (code.Count() == 1 ? App.Application.Texts.Text.Of("processCode.addThisLine") : App.Application.Texts.Text.Of("processCode.addTheseLines")) + newLine
                + string.Join(newLine, code);
            var plainRow = DataCode.RowVariable(table);
            var plainGridRow = DataCode.GridRowVariable(plainRow);
            IReadOnlyList<string> Whole() => DataCode.RowsBlock(table, gridLabel, grid, plainRow, plainGridRow, DataCode.NumberName, lines(plainRow, plainGridRow));
            var tree = CSharpSyntaxTree.ParseText(text);
            var root = tree.GetRoot();
            if (root.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } broken)
                return (null, App.Application.Texts.Text.Of("processCode.doesNotParseFixFirst", new { line = broken.Location.GetLineSpan().StartLinePosition.Line + 1, message = broken.GetMessage(), byHand = ByHand(Whole()) }));
            var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Where(m => StepOf(m) == stepId).ToList();
            if (methods.Count != 1)
                return (null, (methods.Count == 0 ? App.Application.Texts.Text.Of("processCode.stepExitNotFound") : App.Application.Texts.Text.Of("processCode.twoStepExits"))
                    + $"; {ByHand(Whole())}");
            var method = methods[0];
            var name = method.Identifier.ValueText;
            if (method.Body is not { } body)
                return (null, App.Application.Texts.Text.Of("processCode.oneExpression", new { name, byHand = ByHand(Whole()) }));

            var markers = Markers(body, table);
            if (markers.Count > 1)
                return (null, App.Application.Texts.Text.Of("processCode.markerTwice", new { name, marker = DataCode.PostWorkMarker(table), byHand = ByHand(Whole()) }));
            if (markers.Count == 1)
            {
                // The loop is there: the columns' lines go above its marker, with the marker's indentation.
                var marker = markers[0];
                if (OpenOf(body, table, marker.SpanStart, rows: true) is not { Loop: { } loop } open || loop.Grid != grid)
                    return (null, App.Application.Texts.Text.Of("processCode.noLongerOpensRows", new { name, table, grid = gridLabel, open = DataCode.RowsOpenLine(table, plainRow, plainGridRow), loop = DataCode.ForeachLine(plainGridRow, grid), marker = DataCode.PostWorkMarker(table), byHand = ByHand(lines(plainRow, plainGridRow)) }));
                var added = lines(open.Row, loop.GridRow);
                if (!OnItsOwnLine(text, marker.SpanStart))
                    return (null, App.Application.Texts.Text.Of("processCode.markerNotOwnLine", new { marker = DataCode.PostWorkMarker(table), name, byHand = ByHand(added) }));
                var at = LineStart(text, marker.SpanStart);
                return (text.Insert(at, Indented(added, text[at..marker.SpanStart], newLine)), null);
            }

            // A new loop, before the method's last statement, its "return StepResult.Continue();" (as Add).
            var used = Identifiers(method);
            var row = FreeName(used, plainRow);
            used.Add(row);
            var gridRow = FreeName(used, DataCode.GridRowVariable(row));
            used.Add(gridRow);
            var block = DataCode.RowsBlock(table, gridLabel, grid, row, gridRow, FreeName(used, DataCode.NumberName), lines(row, gridRow),
                FreeName(used, DataCode.NotSavedName));
            var hand = App.Application.Texts.Text.Of("processCode.addLinesWhereWorkIsDone") + newLine + string.Join(newLine, block);
            if (body.Statements.LastOrDefault() is not ReturnStatementSyntax last || !Calls(last.Expression, "Continue")
                || !OnItsOwnLine(text, last.SpanStart))
                return (null, App.Application.Texts.Text.Of("processCode.doesNotEndWithContinue", new { name, hand }));
            if (Returns(body).FirstOrDefault(r => r != last && !Calls(r.Expression, "Reject") && !ReturnsSavesAnswer(r)) is { } early)
                return (null, App.Application.Texts.Text.Of("processCode.returnsEarly", new { name, line = early.GetLocation().GetLineSpan().StartLinePosition.Line + 1, hand }));
            var start = LineStart(text, last.SpanStart);
            return (text.Insert(start, Indented(["", .. block], text[start..last.SpanStart], newLine)), null);
        }

        /// <summary>
        /// Whether the step's [StepExit] method saves this process's row of the table: it has the table's block (the line that
        /// opens the row, the "// bpm:fields &lt;Table&gt;" line) and calls &lt;Table&gt;Record.Save after its marker. An action's own
        /// code then leaves the save to it (FlowCode.Action, FlowCode.SavedByPostWork): the two share the row in one press. A
        /// grid's loop (SDK 1.18) saves the table's rows the same way: &lt;Table&gt;Rows.Save after its marker.
        /// </summary>
        public static bool SavesRow(string text, Guid stepId, string table)
        {
            var tree = CSharpSyntaxTree.ParseText(text);
            var lines = tree.GetText().Lines;
            foreach (var method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (StepOf(method) != stepId || method.Body is not { } body)
                    continue;
                foreach (var block in BlocksOf(body, lines).Where(b => b.Table == table))
                {
                    var saver = block.Loop is null ? DataCode.RecordFile(table) : DataCode.RowsFile(table);
                    if (body.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(call => call.SpanStart > lines[block.Marker].Start
                        && call.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Save" } access && LastName(access.Expression) == saver))
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The text without the field's lines - or, with value (field null), the ready value's - in the table's block of the step's
        /// method: only lines as the designer writes them (DataCode.BindingOf, DataCode.ValueOf), of the column given or of every
        /// column; a block then left with no line between the line that opens the row and its marker, those, its save and its
        /// comment as the designer writes them (either shape), goes whole - with the empty line above it - unless keepBlock: an
        /// action of the step sets the row and leaves the save to this block (owner's decision 2026-12-02), which then stays with
        /// no field's line. Null: nothing to take out (or code it cannot read safely: the lines stay, and the developer is told of
        /// them).
        /// </summary>
        public static string? Remove(string text, Guid stepId, string table, string? field, string? column, string? value = null, bool keepBlock = false)
        {
            if (Find(text, stepId, table) is not { } found)
                return null;
            var (source, block) = found;
            var lines = source.Lines;
            string At(int i) => i >= 0 && i < lines.Count ? lines[i].ToString().Trim() : "";
            // A grid's loop (SDK 1.18): field is the grid (all its columns' lines, and the loop) or one of its columns ("Grid.Column").
            bool MineInLoop(string line, Loop loop) =>
                field is not null && DataCode.GridBindingOf(line, block.Row, loop.GridRow) is { } cell
                && (field == loop.Grid || field == DataCode.GridColumn(loop.Grid, cell.Field)) && (column is null || cell.Column == column);
            bool Mine(string line) =>
                block.Loop is { } loop && field is not null ? MineInLoop(line, loop)
                : field is not null
                    ? DataCode.BindingOf(line, block.Row) is { } binding && binding.Field == field && (column is null || binding.Column == column)
                    : value is not null && DataCode.ValueOf(line, block.Row) is { } ready && ready.Value == value && (column is null || ready.Column == column);
            var drop = new HashSet<int>();
            for (var i = block.Open + 1; i < block.Marker; i++)
                if (Mine(At(i)))
                    drop.Add(i);
            var wholeGrid = block.Loop is { } gridLoop && field == gridLoop.Grid;
            if (drop.Count == 0 && !wholeGrid)
                return null;
            var rest = Enumerable.Range(block.Open + 1, block.Marker - block.Open - 1).Where(i => !drop.Contains(i)).ToList();
            if (block.Loop is { } around)
            {
                // The loop goes whole, as the designer writes it, once no line is left in it (the grid deleted: always).
                if ((!keepBlock || wholeGrid) && rest.All(i => At(i).Length == 0) && LoopLines(lines, block, around, table) is { } loopLines)
                    drop.UnionWith(loopLines);
                if (drop.Count == 0)
                    return null;
            }
            var open = At(block.Open);
            var saved = block.Loop is null ? SaveLength(lines, block, table) : 0;
            // A record chosen in a Dropdown (2026-12-05): its open line, and the line after the save that sets the Dropdown.
            var opened = block.Opener is string dropdown ? new OpenedBy(dropdown, []) : null;
            if (opened is not null && saved > 0 && DataCode.IsChosenLine(At(block.Marker + saved + 1), opened.Dropdown, block.Row))
                saved++;
            if (block.Loop is null && !keepBlock && rest.All(i => At(i).Length == 0) && saved > 0
                && (opened is not null ? open == opened.OpenLine(table, block.Row) : open == DataCode.OpenLine(table, block.Row) || open == DataCode.FirstOpenLine(table, block.Row)))
            {
                drop.UnionWith([block.Open, .. rest, .. Enumerable.Range(block.Marker, saved + 1)]);
                // Its comment, and the empty line the designer put above it.
                if (At(block.Open - 1) == DataCode.PostWorkComment(table))
                {
                    drop.Add(block.Open - 1);
                    if (block.Open >= 2 && At(block.Open - 2).Length == 0)
                        drop.Add(block.Open - 2);
                }
            }
            var kept = new StringBuilder();
            foreach (var line in lines)
                if (!drop.Contains(line.LineNumber))
                    kept.Append(source.ToString(line.SpanIncludingLineBreak));
            return kept.ToString();
        }

        /// <summary>
        /// The text with the table's blocks of the first shape (2026-12-01, before the block was made plain) brought to the present
        /// one, for a record file of the present shape (its Save answers a StepResult): in each [StepExit] method, a block whose two
        /// save lines are still as the designer wrote them (DataCode.SaveLines savesASentence) gets the one save line instead - Save's
        /// answer named so that the method has no other use of the name - and its open line, while as first written, the block's
        /// comment line above a plain open line. Nothing else changes, the line ends included. Null: nothing to change (or code
        /// that does not parse).
        /// </summary>
        public static string? Upgrade(string text, string table)
        {
            var tree = CSharpSyntaxTree.ParseText(text);
            var root = tree.GetRoot();
            if (root.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error))
                return null;
            var source = tree.GetText();
            var lines = source.Lines;
            var instead = new Dictionary<int, IReadOnlyList<string>>(); // a line → the lines in its place (none: it goes)
            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (StepOf(method) is null || method.Body is not { } body)
                    continue;
                var used = Identifiers(method);
                foreach (var block in BlocksOf(body, lines).Where(b => b.Table == table && b.Loop is null))
                {
                    var first = DataCode.SaveLines(table, block.Row, savesASentence: true);
                    if (!Same(lines, block.Marker + 1, first))
                        continue;
                    var notSaved = FreeName(used, DataCode.NotSavedName);
                    used.Add(notSaved);
                    instead[block.Marker + 1] = DataCode.SaveLines(table, block.Row, notSaved: notSaved);
                    foreach (var i in Enumerable.Range(block.Marker + 2, first.Count - 1))
                        instead[i] = [];
                    if (lines[block.Open].ToString().Trim() == DataCode.FirstOpenLine(table, block.Row))
                        instead[block.Open] = block.Open > 0 && lines[block.Open - 1].ToString().Trim().Length == 0
                            ? [DataCode.PostWorkComment(table), DataCode.OpenLine(table, block.Row)]
                            : ["", DataCode.PostWorkComment(table), DataCode.OpenLine(table, block.Row)];
                }
            }
            if (instead.Count == 0)
                return null;
            var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var written = new StringBuilder();
            foreach (var line in lines)
            {
                if (!instead.TryGetValue(line.LineNumber, out var with))
                {
                    written.Append(source.ToString(line.SpanIncludingLineBreak));
                    continue;
                }
                var own = line.ToString();
                var indent = own[..(own.Length - own.TrimStart().Length)];
                foreach (var (part, n) in with.Select((part, n) => (part, n)))
                    written.Append(part.Length == 0 ? "" : indent + part)
                        .Append(n == with.Count - 1 ? source.ToString(TextSpan.FromBounds(line.End, line.EndIncludingLineBreak)) : newLine);
            }
            return written.ToString();
        }

        // The lines of a grid's loop as the designer writes it (DataCode.RowsBlock): its comment and the empty line above it, the
        // counter, the loop - its brace, the number, the line that opens the row, the marker, the save, its closing brace - and the
        // RemoveGone line after it, if it is still there. Null: the loop was changed by hand (then it stays).
        private static IEnumerable<int>? LoopLines(TextLineCollection lines, Block block, Loop loop, string table)
        {
            string At(int i) => i >= 0 && i < lines.Count ? lines[i].ToString().Trim() : "";
            var first = lines.GetLineFromPosition(loop.Statement.SpanStart).LineNumber;
            if (At(first) != DataCode.ForeachLine(loop.GridRow, loop.Grid) || At(first + 1) != "{" || block.Open != first + 3)
                return null;
            var counter = Regex.Match(At(first - 1), @"^var (\w+) = 0;$");
            if (!counter.Success)
                return null;
            var number = counter.Groups[1].Value;
            var save = $@"^if \({Regex.Escape(DataCode.RowsFile(table))}\.Save\(request\.Context, {Regex.Escape(block.Row)}, {Regex.Escape(number)}\) is StepResult (\w+)\) return \1;$";
            if (At(first + 2) != DataCode.CountLine(number) || !Regex.IsMatch(At(block.Marker + 1), save) || At(block.Marker + 2) != "}")
                return null;
            var end = block.Marker + 2;
            if (At(end + 1) == DataCode.RemoveGoneLine(table, loop.Grid, loop.GridRow))
                end++;
            var from = first - 1;
            if (DataCode.IsRowsComment(At(from - 1), table))
            {
                from--;
                if (from >= 1 && At(from - 1).Length == 0)
                    from--;
            }
            return Enumerable.Range(from, end - from + 1);
        }

        // How many lines after the block's marker are its save as the designer writes it - the present line (1) or the first
        // shape's two; 0: changed by hand.
        private static int SaveLength(TextLineCollection lines, Block block, string table)
        {
            var after = block.Marker + 1;
            if (after < lines.Count && DataCode.IsSaveLine(lines[after].ToString().Trim(), table, block.Row))
                return 1;
            var first = DataCode.SaveLines(table, block.Row, savesASentence: true);
            return Same(lines, after, first) ? first.Count : 0;
        }

        // The lines from index on are these (trimmed), one by one.
        private static bool Same(TextLineCollection lines, int index, IReadOnlyList<string> these) =>
            index + these.Count <= lines.Count && these.Select((line, n) => lines[index + n].ToString().Trim() == line.Trim()).All(same => same);

        /// <summary>The lines (1-based) of the table's block in the step's method that still name the field's form property.</summary>
        public static IReadOnlyList<int> Naming(string text, Guid stepId, string table, string field)
        {
            if (Find(text, stepId, table) is not { } found)
                return [];
            var (source, block) = found;
            var from = block.Open;
            var to = block.Marker;
            var named = new Regex($@"\b[Ff]orm\.{Regex.Escape(field)}\b");
            if (block.Loop is { } loop)
            {
                // A grid's loop: a column's cell is read from the grid row; the grid itself is named by the loop and RemoveGone.
                from = source.Lines.GetLineFromPosition(loop.Statement.SpanStart).LineNumber;
                to = Math.Min(source.Lines.Count - 1, source.Lines.GetLineFromPosition(loop.Statement.Span.End).LineNumber + 1);
                named = DataCode.GridColumnOf(field) is { } cell
                    ? new Regex($@"\b{Regex.Escape(loop.GridRow)}\.{Regex.Escape(cell.Column)}\b")
                    : new Regex($@"\b[Ff]orm\.{Regex.Escape(field)}\b");
            }
            return Enumerable.Range(from, to - from + 1)
                .Where(i => named.IsMatch(source.Lines[i].ToString())).Select(i => i + 1).ToList();
        }

        // The step's one [StepExit] method's block of the table, in a text that parses; null otherwise.
        private static (SourceText Source, Block Block)? Find(string text, Guid stepId, string table)
        {
            var tree = CSharpSyntaxTree.ParseText(text);
            var root = tree.GetRoot();
            if (root.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error))
                return null;
            var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Where(m => StepOf(m) == stepId).ToList();
            if (methods is not [{ Body: { } body }])
                return null;
            var source = tree.GetText();
            var blocks = BlocksOf(body, source.Lines).Where(b => b.Table == table).ToList();
            return blocks is [var block] ? (source, block) : null;
        }

        // Each table's block in a method's body: its marker, and the last line above it that opens the table's row - this
        // process's row (<Table>Record.Open), or a grid row's (<Table>Rows.Open, inside the grid's loop).
        private static List<Block> BlocksOf(BlockSyntax body, TextLineCollection lines)
        {
            var blocks = new List<Block>();
            foreach (var marker in Markers(body, null))
            {
                var table = DataCode.PostWorkTable(marker.ToString().Trim())!;
                if ((OpenOf(body, table, marker.SpanStart, rows: false) ?? OpenOf(body, table, marker.SpanStart, rows: true)) is { } open)
                    blocks.Add(new Block(table, open.Row, lines.GetLineFromPosition(open.Position).LineNumber, lines.GetLineFromPosition(marker.SpanStart).LineNumber,
                        open.Loop, open.Opener));
            }
            return blocks;
        }

        // The Post-work markers in a method's body (of one table, or of any).
        private static List<SyntaxTrivia> Markers(BlockSyntax body, string? table) =>
            body.DescendantTrivia()
                .Where(t => t.IsKind(SyntaxKind.SingleLineCommentTrivia) && DataCode.PostWorkTable(t.ToString().Trim()) is string named
                    && (table is null || named == table))
                .ToList();

        // The last declaration above the marker whose value is <Table>Record.Open(...) - or, rows: <Table>Rows.Open(...) in a loop
        // over a grid ("foreach (var row in request.Form.<Grid> ?? ...)", the grid's loop) -: the row's name and where it starts. A
        // record's Open given the Dropdown's value - request.Form.<Dropdown> - opens the record chosen there (2026-12-05): Opener.
        private static (string Row, int Position, Loop? Loop, string? Opener)? OpenOf(BlockSyntax body, string table, int before, bool rows)
        {
            var opener = rows ? DataCode.RowsFile(table) : DataCode.RecordFile(table);
            var open = body.DescendantNodes().OfType<LocalDeclarationStatementSyntax>()
                .Where(d => d.SpanStart < before && d.Declaration.Variables.Count == 1
                    && d.Declaration.Variables[0].Initializer?.Value is InvocationExpressionSyntax
                    {
                        Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Open" } access
                    }
                    && LastName(access.Expression) == opener)
                .LastOrDefault();
            if (open is null)
                return null;
            if (!rows)
                return (open.Declaration.Variables[0].Identifier.ValueText, open.SpanStart, null,
                    ((InvocationExpressionSyntax)open.Declaration.Variables[0].Initializer!.Value).ArgumentList.Arguments is [_, var chosen]
                        ? GridOf(chosen.Expression) : null);
            // The grid's loop around it, holding the marker too.
            if (open.Ancestors().OfType<ForEachStatementSyntax>().FirstOrDefault() is not { } loop || loop.Span.End <= before
                || GridOf(loop.Expression) is not string grid)
                return null;
            return (open.Declaration.Variables[0].Identifier.ValueText, open.SpanStart, new Loop(grid, loop.Identifier.ValueText, loop), null);
        }

        // The form property an expression reads: request.Form.<Field>, maybe "?? []" (or anything) after it - the grid a loop goes
        // over, the Dropdown a record is opened by; null: something else.
        private static string? GridOf(ExpressionSyntax expression)
        {
            if (expression is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression } coalesce)
                expression = coalesce.Left;
            return expression is MemberAccessExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Form", Expression: IdentifierNameSyntax { Identifier.ValueText: "request" } },
                Name: var grid
            }
                ? grid.Identifier.ValueText
                : null;
        }

        // The step a method is the Post-work of: [StepExit("<guid>")] (the way the designer writes it and finds it).
        private static Guid? StepOf(MethodDeclarationSyntax method)
        {
            foreach (var attribute in method.AttributeLists.SelectMany(l => l.Attributes))
                if (LastName(attribute.Name) is "StepExit" or "StepExitAttribute"
                    && attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression is LiteralExpressionSyntax literal
                    && Guid.TryParse(literal.Token.ValueText, out var id))
                    return id;
            return null;
        }

        // The method's return statements - not those of a lambda or a local function in it.
        private static IEnumerable<ReturnStatementSyntax> Returns(BlockSyntax body) =>
            body.DescendantNodes(n => n is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)).OfType<ReturnStatementSyntax>();

        // StepResult.<member>(...).
        private static bool Calls(ExpressionSyntax? expression, string member) =>
            expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }
            && access.Name.Identifier.ValueText == member && LastName(access.Expression) == "StepResult";

        // The return of a block's save line (DataCode.SaveLines), "if (<Table>Record.Save(...) is StepResult notSaved) return notSaved;":
        // Save's answer, which is only ever a refusal - another table's block may follow it.
        private static bool ReturnsSavesAnswer(ReturnStatementSyntax statement) =>
            statement.Expression is IdentifierNameSyntax returned
            && statement.Parent is IfStatementSyntax
            {
                Condition: IsPatternExpressionSyntax
                {
                    Expression: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Save" } },
                    Pattern: DeclarationPatternSyntax { Designation: SingleVariableDesignationSyntax answer } declared
                }
            }
            && answer.Identifier.ValueText == returned.Identifier.ValueText && LastName(declared.Type) == "StepResult";

        // The names a method uses (its identifiers).
        private static HashSet<string> Identifiers(MethodDeclarationSyntax method) =>
            method.DescendantTokens().Where(t => t.IsKind(SyntaxKind.IdentifierToken)).Select(t => t.ValueText).ToHashSet();

        // A name nothing in the method uses yet - leave, leave2...; with suffix, nor that name with it (the first shape's
        // "leaveProblem").
        private static string FreeName(HashSet<string> used, string first, string? suffix = null)
        {
            var name = first;
            for (var i = 2; used.Contains(name) || (suffix is not null && used.Contains(name + suffix)); i++)
                name = first + i;
            return name;
        }

        // A name as written, without what qualifies it (App.Sdk.Tables.User → User); also RecordCode's and LookupCode's.
        internal static string LastName(SyntaxNode node) => node switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            _ => node.ToString()
        };

        // Lines at the indentation given; an empty one stays empty.
        private static string Indented(IEnumerable<string> lines, string indent, string newLine) =>
            string.Concat(lines.Select(line => (line.Length == 0 ? "" : indent + line) + newLine));

        internal static int LineStart(string text, int position) =>
            position == 0 ? 0 : text.LastIndexOf('\n', position - 1) + 1;

        internal static bool OnItsOwnLine(string text, int position) =>
            string.IsNullOrWhiteSpace(text[LineStart(text, position)..position]);
    }
}
