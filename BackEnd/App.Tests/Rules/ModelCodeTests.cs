using CleanApp.API.Extensions;

namespace App.Tests.Rules
{
    /// <summary>
    /// "Edit table…" writes into a table's class (2026-11-27 "Add column…", 2026-12-02; FrontEnd/CLAUDE.md "Data panel", ModelCode):
    /// new property lines go above that class's closing brace, with its members' indentation and the file's own line ends, and
    /// nothing else in the file changes - another class, a comment or a string holding a brace never misleads it. A name the
    /// class already has (any case, Id too) is refused, as is a class the file does not hold. A property is renamed with the
    /// nameof() in the class's attributes, changed in place (its type, "?", [MaxLength], [References], [Required], a text's = "")
    /// or removed with the comment above it; one the class no longer has is refused.
    /// </summary>
    public sealed class ModelCodeTests
    {
        // A file as git may check it out (CRLF on Windows): the tests start from LF and make CRLF themselves.
        private static readonly string Leave = LeaveFile.Replace("\r\n", "\n");

        private const string LeaveFile = """
            using App.Sdk;

            namespace App.Processes.LeaveRequest2
            {
                // A note with a brace } in it.
                [DataModel("05a8eadb-3d2d-4cb0-b85a-97b5a6f4ece8")]
                public sealed class Leave
                {
                    public Guid Id { get; set; }
                    public string Text { get; set; } = "}";
                }

                public sealed class Other
                {
                    public int Value { get; set; }
                }
            }
            """;

        [Fact]
        public void The_lines_go_above_the_classs_closing_brace_with_its_members_indentation()
        {
            var (text, error) = ModelCode.AddProperties(Leave, "Leave", [("Days", "public decimal? Days { get; set; }"), ("Note", "public string? Note { get; set; }")]);

            Assert.Null(error);
            Assert.Equal(Leave.Replace(
                "        public string Text { get; set; } = \"}\";\n",
                "        public string Text { get; set; } = \"}\";\n        public decimal? Days { get; set; }\n        public string? Note { get; set; }\n"), text);
        }

        [Fact]
        public void The_files_own_line_ends_are_kept()
        {
            var windows = Leave.Replace("\n", "\r\n");

            var (text, _) = ModelCode.AddProperties(windows, "Leave", [("Days", "public int Days { get; set; }")]);

            Assert.Contains("= \"}\";\r\n        public int Days { get; set; }\r\n    }", text, StringComparison.Ordinal);
            Assert.DoesNotContain("\r\r", text, StringComparison.Ordinal);
            Assert.Equal(windows.Split("\r\n").Length + 1, text!.Split("\r\n").Length);
        }

        [Theory]
        [InlineData("Text")]
        [InlineData("text")]
        [InlineData("Id")]
        public void A_name_the_class_already_has_is_refused(string name)
        {
            var (text, error) = ModelCode.AddProperties(Leave, "Leave", [(name, $"public int {name} {{ get; set; }}")]);

            Assert.Null(text);
            Assert.StartsWith("Leave already has", error, StringComparison.Ordinal);
        }

        [Fact]
        public void A_class_the_file_does_not_hold_is_refused()
        {
            var (text, error) = ModelCode.AddProperties(Leave, "Absence", [("Days", "public int Days { get; set; }")]);

            Assert.Null(text);
            Assert.Equal("The class Absence is not in its file any more.", error);
        }

        // ---- "Edit table…" (2026-12-02): a property renamed, changed or removed in place ------------------------------------

        private static readonly string Edited = EditedFile.Replace("\r\n", "\n");

        private const string EditedFile = """
            using App.Sdk;

            namespace App.Processes.LeaveRequest2
            {
                [DataModel("05a8eadb-3d2d-4cb0-b85a-97b5a6f4ece8"), Unique(nameof(Days), nameof(Year))]
                public sealed class Leave
                {
                    public Guid Id { get; set; }
                    public int Days { get; set; }
                    public int Year { get; set; }
                    // Why the person asked.
                    [MaxLength(200)] public string? Note { get; set; }
                    [Required, MaxLength(50)] public string? Code { get; set; }
                    [References(typeof(App.Sdk.Tables.User))] public Guid? WhoId { get; set; }
                    public string? Name { get; set; }
                }
            }
            """;

        [Fact]
        public void A_rename_changes_the_property_and_the_nameof_in_the_classs_attributes_and_nothing_else()
        {
            var (text, error) = ModelCode.Edit(Edited, "Leave", [new("Days", NewName: "Total")]);

            Assert.Null(error);
            Assert.Equal(Edited.Replace("public int Days", "public int Total").Replace("nameof(Days)", "nameof(Total)"), text);
        }

        [Fact]
        public void A_removed_property_goes_with_its_comment_and_the_others_change_in_place_keeping_the_line_ends()
        {
            var windows = Edited.Replace("\n", "\r\n");

            var (text, error) = ModelCode.Edit(windows, "Leave", [
                new("Note", Remove: true),
                new("Code", Nullable: true, SetsLength: true, Length: 100),
                new("WhoId", SetsReferences: true, References: null),
                new("Year", ElementType: "decimal", Nullable: true),
                new("Name", Nullable: false)]);

            Assert.Null(error);
            Assert.Equal(windows
                .Replace("        // Why the person asked.\r\n        [MaxLength(200)] public string? Note { get; set; }\r\n", "")
                .Replace("[Required, MaxLength(50)] public string? Code", "[MaxLength(100)] public string? Code")
                .Replace("[References(typeof(App.Sdk.Tables.User))] public Guid? WhoId", "public Guid? WhoId")
                .Replace("public int Year", "public decimal? Year")
                .Replace("public string? Name { get; set; }", "public string Name { get; set; } = \"\";"), text);

            // Made optional again, the text loses its = "".
            var (back, _) = ModelCode.Edit(text!, "Leave", [new("Name", Nullable: true)]);
            Assert.Contains("public string? Name { get; set; }\r\n", back, StringComparison.Ordinal);
        }

        [Fact]
        public void A_property_the_class_no_longer_has_or_a_name_it_has_is_refused()
        {
            var (text, error) = ModelCode.Edit(Edited, "Leave", [new("Hours", NewName: "Minutes")]);
            Assert.Null(text);
            Assert.Equal("The class Leave has no property Hours as its code last compiled (the file changed since); wait until it compiles, then edit the table.", error);

            (text, error) = ModelCode.Edit(Edited, "Leave", [new("Days", NewName: "year")]);
            Assert.Null(text);
            Assert.Equal("Leave already has Year.", error);
        }
    }
}
