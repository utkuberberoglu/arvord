using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Domain.Entities;
using CleanApp.API.Extensions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text;

namespace App.Tests.Rules
{
    /// <summary>
    /// A process's form class is one file (user decision 2026-12-01: "it must be a single file; two of the same thing cannot
    /// be"; BackEnd/CLAUDE.md "Process code", FormCode). The page designer writes the fields only between the
    /// "// bpm:form-fields begin" and "// bpm:form-fields end" lines of &lt;Process&gt;FormData.cs and keeps every other byte of
    /// the file - the developer's members, comments and line ends. A file without the lines gets them at the top of its class.
    /// An old pair - &lt;Process&gt;FormData.cs and the &lt;Process&gt;FormData.g.cs part the designer wrote until then - becomes
    /// the one file with the same fields, and the .g.cs goes. A table's row class stays nested in the form class. A file whose
    /// class cannot be found is left as it is (both files, when there are two), and the designer says why. "Form data" opens
    /// the one file and "Go to code" points into it.
    /// </summary>
    public sealed class FormCodeTests
    {
        private static readonly Guid ProcessId = Guid.Parse("7c1e5a20-4b6d-4f3a-9e8b-1d2c3b4a5f60");
        private static readonly Guid DayCount = Guid.Parse("0a6f2c11-3e4d-4b5a-8c7d-6e5f4a3b2c10");
        private static readonly Guid Reason = Guid.Parse("1b7e3d22-4f5e-4c6b-9d8e-7f6a5b4c3d21");
        private static readonly Guid Manager = Guid.Parse("2c8f4e33-5a6f-4d7c-8e9f-8a7b6c5d4e32");
        private static readonly Guid Lines = Guid.Parse("3d9a5f44-6b7a-4e8d-9f0a-9b8c7d6e5f43");
        private static readonly Guid Item = Guid.Parse("4e0b6a55-7c8b-4f9e-8a1b-0c9d8e7f6a54");
        private static readonly Guid Quantity = Guid.Parse("5f1c7b66-8d9c-4a0f-9b2c-1d0e9f8a7b65");
        private static readonly Guid Note = Guid.Parse("6a2d8c77-9e0d-4b1a-8c3d-2e1f0a9b8c76");

        private const string Form = "LeavesFormData";

        private static TemplateWorkflowField Field(Guid id, string code, string label, string type, int order, Guid? table = null) =>
            new() { Id = id, Templateworkflowid = ProcessId, Code = code, Label = label, Datatype = type, Sortorder = order, Parentfieldid = table };

        private static readonly TemplateWorkflowField[] Simple =
        [
            Field(DayCount, "DayCount", "Day count", FieldDataTypes.Decimal, 0),
            Field(Reason, "Reason", "Reason", FieldDataTypes.Text, 1)
        ];

        private static readonly TemplateWorkflowField[] WithTable =
        [
            Field(DayCount, "DayCount", "Day count", FieldDataTypes.Decimal, 0),
            Field(Manager, "Manager", "Manager", FieldDataTypes.Reference, 1),
            Field(Lines, "Lines", "Lines", FieldDataTypes.Table, 2),
            Field(Item, "Item", "Item", FieldDataTypes.Text, 0, Lines),
            Field(Quantity, "Quantity", "Quantity", FieldDataTypes.Decimal, 1, Lines)
        ];

        // ---- The block in a file's text (FormCode) --------------------------------------------------

        [Fact]
        public void The_block_is_rewritten_and_the_developers_members_outside_it_are_kept_exactly()
        {
            var before = $$"""
                using App.Sdk;

                namespace App.Processes.Leaves
                {
                    // A note with a brace } in it.
                    public sealed class LeavesFormData
                    {
                        public const string Words = "// bpm:form-fields end";

                """;
            var after = """
                        // bpm:form-fields end

                        /// <summary>Mine: twice the days.</summary>
                        public decimal Twice => (DayCount ?? 0) * 2;
                    }
                }

                """;
            var text = before + $$"""
                        // bpm:form-fields begin - whatever words the developer left here
                        /// <summary>"Old" (Text).</summary>
                        [Field("{{Note}}")]
                        public string? Old { get; set; }

                """ + after;

            var (written, error) = FormCode.Write(text, Form, FormCode.Members(Simple));

            Assert.Null(error);
            Assert.NotNull(written);
            var beginAt = written.IndexOf("        " + FormCode.Begin, StringComparison.Ordinal);
            Assert.Equal(before, written[..beginAt]);
            Assert.EndsWith(after, written, StringComparison.Ordinal);
            Assert.Equal($$"""
                        /// <summary>"Day count" (Decimal).</summary>
                        [Field("{{DayCount}}")]
                        public decimal? DayCount { get; set; }

                        /// <summary>"Reason" (Text).</summary>
                        [Field("{{Reason}}")]
                        public string? Reason { get; set; }

                """, Inside(written));
            Assert.DoesNotContain("Old", Inside(written), StringComparison.Ordinal);
            // Written again with the same fields, nothing changes.
            Assert.Equal(written, FormCode.Write(written, Form, FormCode.Members(Simple)).Text);
        }

        [Fact]
        public void A_file_without_the_lines_gets_the_block_at_the_top_of_its_class_and_nothing_else_changes()
        {
            var text = """
                namespace App.Processes.Leaves
                {
                    /// <summary>Mine.</summary>
                    public sealed partial class LeavesFormData
                    {
                        public string Mine => "mine";
                    }
                }

                """;

            var (written, error) = FormCode.Write(text, Form, FormCode.Members(Simple));

            Assert.Null(error);
            Assert.NotNull(written);
            var begin = written.Split('\n').Single(l => l.TrimStart().StartsWith(FormCode.Begin, StringComparison.Ordinal));
            Assert.StartsWith("        " + FormCode.Begin, begin, StringComparison.Ordinal);
            // The fields' attributes are App.Sdk's: its using comes with them, the one line added outside the block.
            Assert.Equal($$"""
                using App.Sdk;

                namespace App.Processes.Leaves
                {
                    /// <summary>Mine.</summary>
                    public sealed partial class LeavesFormData
                    {
                {{begin}}
                        /// <summary>"Day count" (Decimal).</summary>
                        [Field("{{DayCount}}")]
                        public decimal? DayCount { get; set; }

                        /// <summary>"Reason" (Text).</summary>
                        [Field("{{Reason}}")]
                        public string? Reason { get; set; }
                        // bpm:form-fields end
                        public string Mine => "mine";
                    }
                }

                """, written);
        }

        [Fact]
        public void A_tables_row_class_stays_nested_in_the_form_class_and_the_developers_use_of_it_is_kept()
        {
            var mine = "        public int LineCount => Lines?.Count ?? 0;\n        public static LinesRow Empty() => new();\n";
            var text = "using App.Sdk;\n\nnamespace App.Processes.Leaves\n{\n    public sealed class LeavesFormData\n    {\n" + mine + "    }\n}\n";

            var (first, _) = FormCode.Write(text, Form, FormCode.Members(WithTable));
            // A column added later: only the block changes.
            var (written, error) = FormCode.Write(first!, Form, FormCode.Members(
                [.. WithTable, Field(Note, "Note", "Note", FieldDataTypes.Text, 2, Lines)]));

            Assert.Null(error);
            Assert.NotNull(written);
            Assert.Contains(mine, written, StringComparison.Ordinal);
            var type = Class(written, Form);
            var row = Assert.Single(type.Members.OfType<ClassDeclarationSyntax>());
            Assert.Equal("LinesRow", row.Identifier.Text);
            Assert.Equal(new[] { "Item", "Quantity", "Note" }, row.Members.OfType<PropertyDeclarationSyntax>().Select(p => p.Identifier.Text).ToList());
            Assert.Contains("public List<LinesRow>? Lines { get; set; }", written, StringComparison.Ordinal);
            Assert.Contains($"[Field(\"{Note}\")]", Inside(written), StringComparison.Ordinal);
            // A record-picking field brings its key too.
            Assert.Contains("public Guid? ManagerId => Manager?.Id;", Inside(written), StringComparison.Ordinal);
        }

        [Fact]
        public void The_files_line_ends_are_kept()
        {
            var windows = "namespace App.Processes.Leaves\r\n{\r\n    public sealed class LeavesFormData\r\n    {\r\n    }\r\n}\r\n";

            var (first, _) = FormCode.Write(windows, Form, FormCode.Members(WithTable));
            var (written, error) = FormCode.Write(first!, Form, FormCode.Members(Simple));

            Assert.Null(error);
            Assert.NotNull(written);
            Assert.DoesNotMatch("(?<!\r)\n", written);
            Assert.DoesNotContain("\r\r", written, StringComparison.Ordinal);
            Assert.EndsWith("    }\r\n}\r\n", written, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("        // bpm:form-fields begin\n")] // no end
        [InlineData("        // bpm:form-fields end\n        // bpm:form-fields begin\n")] // the wrong way round
        [InlineData("        // bpm:form-fields begin\n        // bpm:form-fields end\n        // bpm:form-fields begin\n        // bpm:form-fields end\n")] // two blocks
        public void Lines_that_are_not_one_begin_and_one_end_are_refused(string lines)
        {
            var text = "namespace App.Processes.Leaves\n{\n    public sealed class LeavesFormData\n    {\n" + lines + "    }\n}\n";

            var (written, error) = FormCode.Write(text, Form, FormCode.Members(Simple));

            Assert.Null(written);
            Assert.StartsWith("LeavesFormData must hold one", error, StringComparison.Ordinal);
        }

        [Fact]
        public void Lines_inside_a_member_or_another_class_are_not_the_forms_block()
        {
            var text = """
                namespace App.Processes.Leaves
                {
                    public sealed class LeavesFormData
                    {
                        public int Total()
                        {
                            // bpm:form-fields begin
                            // bpm:form-fields end
                            return 0;
                        }
                    }
                }

                """;

            var (written, error) = FormCode.Write(text, Form, FormCode.Members(Simple));

            Assert.Null(written);
            Assert.NotNull(error);
        }

        // ---- The designer's writer on a folder (ProcessCodeFileWriter) --------------------------------

        // The process class the writer finds the form by, and the old generated part as the designer wrote it until 2026-12-01.
        private static readonly string ProcessFile = $$"""
            using App.Sdk;

            namespace App.Processes.Leaves
            {
                [Process("{{ProcessId}}")]
                public sealed partial class LeavesProcess : ProcessDefinition<LeavesFormData>
                {
                }
            }

            """;

        private static readonly string OldMembers = $$"""
                    /// <summary>"Day count" (Decimal).</summary>
                    [Field("{{DayCount}}")]
                    public decimal? DayCount { get; set; }

                    /// <summary>"Manager" (Reference).</summary>
                    [Field("{{Manager}}")]
                    public Reference? Manager { get; set; }
                    /// <summary>"Manager": the chosen record's key (its table's PK).</summary>
                    public Guid? ManagerId => Manager?.Id;

                    /// <summary>"Lines" (Table): one LinesRow per row.</summary>
                    [Field("{{Lines}}")]
                    public List<LinesRow>? Lines { get; set; }

                    /// <summary>A row of "Lines".</summary>
                    public sealed class LinesRow
                    {
                        /// <summary>"Item" (Text).</summary>
                        [Field("{{Item}}")]
                        public string? Item { get; set; }

                        /// <summary>"Quantity" (Decimal).</summary>
                        [Field("{{Quantity}}")]
                        public decimal? Quantity { get; set; }
                    }

            """;

        // The same fields as the designer writes them now (a Dropdown's Id said plainly since 2026-12-01).
        private static readonly string Members = OldMembers.Replace("the chosen record's key (its table's PK).", "the chosen record's Id.", StringComparison.Ordinal);

        private static readonly string OldPart = """
            // <auto-generated>
            // Written by the process designer from the fields of "Leaves"; rewritten when they
            // change. Do not edit: add your own members to LeavesFormData.cs (the other part of this class).
            // </auto-generated>
            #nullable enable
            using App.Sdk;

            namespace App.Processes.Leaves
            {
                public sealed partial class LeavesFormData
                {

            """ + OldMembers.TrimEnd('\n') + """

                }
            }

            """;

        private const string OldForm = """
            namespace App.Processes.Leaves
            {
                /// <summary>Mine.</summary>
                public sealed partial class LeavesFormData
                {
                    public bool IsLong => DayCount > 5;
                }
            }

            """;

        private static TemplateWorkflow Design(params TemplateWorkflowField[] fields) =>
            new() { Id = ProcessId, Name = "Leaves", TemplateWorkflowFields = fields.ToList() };

        private static void InFolder(Action<string, ProcessCodeFileWriter> test)
        {
            var root = Path.Combine(Path.GetTempPath(), "arvord-tests", "form-code-" + Guid.NewGuid().ToString("N"));
            var folder = Path.Combine(root, "Leaves");
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllText(Path.Combine(folder, "LeavesProcess.cs"), ProcessFile);
                test(folder, new ProcessCodeFileWriter(root, new PageFileStore(root)));
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void An_old_pair_becomes_one_file_with_the_same_fields_and_the_old_part_is_gone() => InFolder((folder, writer) =>
        {
            var form = Path.Combine(folder, "LeavesFormData.cs");
            var old = Path.Combine(folder, "LeavesFormData.g.cs");
            File.WriteAllText(form, OldForm, new UTF8Encoding(false));
            File.WriteAllText(old, OldPart);

            Assert.Null(writer.WriteFormData(Design(WithTable)));

            Assert.False(File.Exists(old));
            var written = File.ReadAllText(form);
            Assert.Equal(Members, Inside(written));
            // Outside the block: the developer's file as it was, with the using its fields need.
            Assert.Equal("using App.Sdk;\n\n" + OldForm, Outside(written));
            Assert.False(File.ReadAllBytes(form).AsSpan().StartsWith(Encoding.UTF8.Preamble)); // no byte order mark added
            Assert.Single(Directory.GetFiles(folder, "LeavesFormData*"));
        });

        [Fact]
        public void A_file_whose_class_cannot_be_found_is_left_as_it_is_with_the_reason() => InFolder((folder, writer) =>
        {
            var form = Path.Combine(folder, "LeavesFormData.cs");
            var old = Path.Combine(folder, "LeavesFormData.g.cs");
            var renamed = OldForm.Replace("class LeavesFormData", "class LeaveForm", StringComparison.Ordinal);
            File.WriteAllText(form, renamed);
            File.WriteAllText(old, OldPart);
            var formBytes = File.ReadAllBytes(form);
            var oldBytes = File.ReadAllBytes(old);

            var problem = writer.WriteFormData(Design(WithTable));

            Assert.NotNull(problem);
            Assert.StartsWith("The class LeavesFormData is not in its file.", problem, StringComparison.Ordinal);
            Assert.Equal(formBytes, File.ReadAllBytes(form));
            Assert.Equal(oldBytes, File.ReadAllBytes(old));
        });

        [Fact]
        public void Form_data_opens_the_one_file_and_go_to_code_points_to_the_property_in_it() => InFolder((folder, writer) =>
        {
            var form = Path.Combine(folder, "LeavesFormData.cs");
            var old = Path.Combine(folder, "LeavesFormData.g.cs");
            File.WriteAllText(form, OldForm);
            File.WriteAllText(old, OldPart);
            var design = Design(WithTable);

            var opened = writer.EnsureProcessFile(design, ProcessCodeKinds.FormData);

            Assert.Null(opened.Error);
            Assert.Equal(form, opened.Path);
            Assert.False(File.Exists(old)); // opening it merged the old pair, as the next write of the fields would
            Assert.Equal(form, Assert.Single(writer.CodeFiles(design), f => f.Kind == ProcessCodeKinds.FormData).Path);
            var place = Assert.Single(writer.FieldLocations(design, Quantity, "Quantity", null), l => l.Kind == "Form property");
            Assert.Equal(form, place.Path);
            Assert.Equal("public decimal? Quantity { get; set; }", File.ReadAllLines(form)[place.Line!.Value - 1].Trim());
            // Deleting a field's code never takes the form's file.
            Assert.Empty(writer.DeleteFieldCode(design, Quantity, "Quantity"));
            Assert.True(File.Exists(form));
        });

        [Fact]
        public void A_new_process_gets_one_form_file_holding_its_fields()
        {
            var root = Path.Combine(Path.GetTempPath(), "arvord-tests", "form-code-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var writer = new ProcessCodeFileWriter(root, new PageFileStore(root));

                Assert.Null(writer.WriteFormData(Design(WithTable)));

                var form = Assert.Single(Directory.GetFiles(root, "*FormData*.cs", SearchOption.AllDirectories));
                Assert.EndsWith("LeavesFormData.cs", form, StringComparison.Ordinal);
                var text = File.ReadAllText(form);
                Assert.Empty(SyntaxProblems(text));
                Assert.StartsWith("using App.Sdk;", text, StringComparison.Ordinal);
                Assert.Equal(Members, Inside(text));
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        // ---- Helpers ----------------------------------------------------------------------------

        private static ClassDeclarationSyntax Class(string text, string name) =>
            CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().Single(c => c.Identifier.Text == name);

        private static List<string> SyntaxProblems(string text) =>
            CSharpSyntaxTree.ParseText(text).GetDiagnostics().Select(d => d.ToString()).ToList();

        // The lines between the block's two lines ("\n" ends), and the file without them.
        private static string Inside(string text)
        {
            var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
            var begin = lines.FindIndex(l => l.TrimStart().StartsWith(FormCode.Begin, StringComparison.Ordinal));
            var end = lines.FindIndex(l => l.Trim() == FormCode.End);
            return string.Concat(lines.Skip(begin + 1).Take(end - begin - 1).Select(l => l + "\n"));
        }

        private static string Outside(string text)
        {
            var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
            var begin = lines.FindIndex(l => l.TrimStart().StartsWith(FormCode.Begin, StringComparison.Ordinal));
            var end = lines.FindIndex(l => l.Trim() == FormCode.End);
            return string.Join("\n", lines.Take(begin).Concat(lines.Skip(end + 1)));
        }
    }
}
