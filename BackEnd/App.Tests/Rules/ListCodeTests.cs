using App.Application.Features.Designer;
using App.Application.Features.PageDesigner;
using App.Application.Features.Processes;
using App.Tests.Code.Shared;
using CleanApp.API.Extensions;

namespace App.Tests.Rules
{
    /// <summary>
    /// "Edit list…" (2026-12-06): a list's command as the page designer writes it (DataCode.List) is read back - its table, columns,
    /// order, filter, what a row button added - and its body written again with new choices is exactly the list the designer writes for
    /// them, in the file's line ends, the rest of the file as it was; a query changed by hand is not read, a comment in it makes it no
    /// longer the designer's, a command not in the text says nothing.
    /// </summary>
    public sealed class ListCodeTests
    {
        private static readonly ProcessClassNames Names = new("App.Processes.KindsPage", "KindsPageProcess", "KindsPageFormData", "KindRows");

        private static DataTableInfo Table()
        {
            var problems = new List<string>();
            var table = DataCatalog.For(null, [new CompiledModule { DataModels = DataModels.Find(typeof(SharedModule), problems) }]).Single(t => t.Name == nameof(AbsenceKind));
            Assert.Empty(problems);
            return table;
        }

        private static string List(string[] columns, string? orderBy = null, bool descending = false, string? filterColumn = null, string? filterBy = null) =>
            DataCode.List(Names, Table(), "kindRows", columns, orderBy, descending, filterColumn, filterBy);

        [Theory]
        [InlineData("\n")]
        [InlineData("\r\n")]
        public void A_designers_list_is_read_back_and_written_again_as_the_designer_writes_the_new_one(string newline)
        {
            var text = List(["Name"], "Name", false, "Id", "Initiator").ReplaceLineEndings(newline);

            var (list, problem) = ListCode.Read(text, "KINDROWS", "KindRows.cs", "KindRows.cs");

            Assert.Null(problem);
            Assert.Equal(("kindRows", "AbsenceKind", "Name", false, "Id", "Initiator"),
                (list!.Command, list.Table, list.OrderBy, list.Descending, list.FilterColumn, list.FilterBy));
            Assert.Equal(new[] { "Id", "Name" }, list.Columns);
            Assert.Empty(list.Extras);
            // AbsenceKind has a yes/no IsDeleted: the list leaves out the kinds removed from use.
            Assert.True(list.HidesRemoved);
            Assert.Contains(".Where(r => !r.IsDeleted)", text, StringComparison.Ordinal);
            Assert.True(DataCode.SameCode(DataCode.ListBody(Table(), ["Name"], "Name", false, "Id", "Initiator", [], hidesRemoved: true), list.Block));

            var (edited, error) = ListCode.Replace(text, list, DataCode.ListBody(Table(), ["Name", "Days"], "Days", true, null, null, [], hidesRemoved: true));

            Assert.Null(error);
            Assert.Equal(List(["Name", "Days"], "Days", true).ReplaceLineEndings(newline), edited);
        }

        [Fact]
        public void A_list_written_before_it_left_out_removed_rows_is_read_as_written_and_takes_the_step_when_edited()
        {
            var before = List(["Name"]).Replace("\n                .Where(r => !r.IsDeleted)", "", StringComparison.Ordinal);

            var (list, problem) = ListCode.Read(before, "kindRows", "KindRows.cs", "KindRows.cs");

            Assert.Null(problem);
            Assert.False(list!.HidesRemoved);
            Assert.True(DataCode.SameCode(DataCode.ListBody(Table(), ["Name"], null, false, null, null, []), list.Block));
            var (edited, error) = ListCode.Replace(before, list, DataCode.ListBody(Table(), ["Name"], null, false, null, null, [], hidesRemoved: true));
            Assert.Null(error);
            Assert.Equal(List(["Name"]).ReplaceLineEndings("\n"), edited!.ReplaceLineEndings("\n"));
        }

        [Theory]
        [InlineData("Actor")]
        [InlineData("Kind")]
        public void A_filter_by_the_person_acting_or_a_dropdown_is_read_back(string by)
        {
            var (list, problem) = ListCode.Read(List(["Name"], null, false, "Id", by), "kindRows", "KindRows.cs", "KindRows.cs");

            Assert.Null(problem);
            Assert.Equal(("Id", by, (string?)null), (list!.FilterColumn, list.FilterBy, list.OrderBy));
        }

        [Fact]
        public void A_row_buttons_line_and_record_stay_and_what_it_fills_from_the_row_is_read()
        {
            var (text, added) = ButtonCode.AddRowButton(List(["Name", "Days"]), "kindRows", DataCode.RowAction("KindEditProcess", "Edit", "Kind=AbsenceKind;Name=Name"),
                row => DataCode.RowRecord("AbsenceKind", ["Name"], row), "KindRows.cs");
            Assert.Null(added);

            var (list, problem) = ListCode.Read(text!, "kindRows", "KindRows.cs", "KindRows.cs");

            Assert.Null(problem);
            Assert.Equal(new[] { "Id", "Name", "Days" }, list!.Columns);
            Assert.Equal(new[] { "AbsenceKind = new Reference(r.Id, r.Name)" }, list.Extras);
            Assert.Equal(new[] { ("Edit", "AbsenceKind"), ("Edit", "Name") }, list.Filled);
            Assert.True(DataCode.SameCode(DataCode.ListBody(Table(), ["Name", "Days"], null, false, null, null, list.Extras, hidesRemoved: true), list.Block));

            var (edited, error) = ListCode.Replace(text!, list, DataCode.ListBody(Table(), ["Name", "Note"], null, false, null, null, list.Extras, hidesRemoved: true));

            Assert.Null(error);
            Assert.Equal(text!.Replace("r.Days, AbsenceKind", "r.Note, AbsenceKind"), edited);
        }

        [Fact]
        public void A_related_column_is_read_in_the_query_by_its_Id_column_which_stays_and_is_read_back()
        {
            var user = DataCatalog.For(null, []).Single(t => t.Name == "User");
            var text = DataCode.List(Names, Table(), "kindRows", ["Name"], null, false, null, null, [new ListRelated("ByFirstName", "ById", user, "FirstName")]);

            // The Id column it is read by comes along, then the column read from the table it points to.
            Assert.Contains($".Select(r => new {{ r.Id, r.Name, r.ById, ByFirstName = {user.Query}.Where(x => x.Id == r.ById).Select(x => x.FirstName).FirstOrDefault() }})", text, StringComparison.Ordinal);
            var (list, problem) = ListCode.Read(text, "kindRows", "KindRows.cs", "KindRows.cs");
            Assert.Null(problem);
            Assert.Equal(new[] { "Id", "Name", "ById" }, list!.Columns);
            Assert.Equal(new[] { ("ByFirstName", "User", "ById", "FirstName") }, list.Related);
            // The list's rows are still its own table's (a row button's record is of AbsenceKind).
            Assert.Equal(nameof(AbsenceKind), Assert.Single(ButtonCode.Commands(text, "KindRows.cs", "KindRows.cs")).Table);

            var (edited, error) = ListCode.Replace(text, list, DataCode.ListBody(Table(), ["Name"], null, false, null, null, [], [new ListRelated("ByEmail", "ById", user, "Email")], true));
            Assert.Null(error);
            Assert.Equal(DataCode.List(Names, Table(), "kindRows", ["Name"], null, false, null, null, [new ListRelated("ByEmail", "ById", user, "Email")]), edited);
        }

        [Fact]
        public void A_list_changed_by_hand_is_not_the_designers_and_one_not_there_says_nothing()
        {
            var (none, why) = ListCode.Read(List(["Name"]).Replace(".ToList();", ".Take(5).ToList();"), "kindRows", "KindRows.cs", "KindRows.cs");
            Assert.Null(none);
            Assert.StartsWith("The code of the list \"kindRows\" was changed by hand (KindRows.cs:", why, StringComparison.Ordinal);

            // A comment in the body: read, but no longer the designer's text.
            var (commented, _) = ListCode.Read(List(["Name"]).Replace(".ToList();", ".ToList(); // mine"), "kindRows", "KindRows.cs", "KindRows.cs");
            Assert.False(DataCode.SameCode(DataCode.ListBody(Table(), ["Name"], null, false, null, null, [], hidesRemoved: true), commented!.Block));

            Assert.Equal(((ListQuery?)null, (string?)null), ListCode.Read(List(["Name"]), "other", "KindRows.cs", "KindRows.cs"));

            // Changed since it was read: nothing written.
            var (read, _) = ListCode.Read(List(["Name"]), "kindRows", "KindRows.cs", "KindRows.cs");
            var (later, error) = ListCode.Replace(List(["Name", "Days"]), read!, DataCode.ListBody(Table(), ["Days"], null, false, null, null, []));
            Assert.Null(later);
            Assert.StartsWith("The code of the list \"kindRows\" changed meanwhile", error, StringComparison.Ordinal);
        }
    }
}
