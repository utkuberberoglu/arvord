using App.Application.Features.Projects;
using System.Text.Json.Nodes;

namespace App.Tests.Rules
{
    /// <summary>
    /// The work tracker's rich text (2026-11-06, the work tracking plan's P2; BackEnd/CLAUDE.md "Ticket tracking"): a ticket's
    /// description and comments are a document of our own - checked against what a document may hold (no other block, no
    /// other style, a link only to http, https or mailto, an image only of the ticket's own pictures, 256 KB, 6 levels, a
    /// table of 50 rows and 20 columns at most) and written in one form; a text of plain paragraphs is kept as plain text,
    /// as every text was before; a plain text is read as paragraphs with its mentions. Mentions, pictures and words are
    /// found wherever they sit - in a table, a list, a code block.
    /// </summary>
    public sealed class RichTextTests
    {
        private static readonly Guid Ayse = Guid.Parse("11111111-1111-1111-1111-111111111111");
        private static readonly Guid Can = Guid.Parse("22222222-2222-2222-2222-222222222222");
        private static readonly Guid Picture = Guid.Parse("33333333-3333-3333-3333-333333333333");
        private static readonly Dictionary<Guid, string> Names = new() { [Ayse] = "Ayşe Kaya", [Can] = "Can Demir" };
        private static readonly HashSet<Guid> NoFiles = [];

        private static string Doc(params JsonNode[] blocks) => new JsonObject { ["v"] = 1, ["blocks"] = new JsonArray(blocks) }.ToJsonString();

        private static JsonObject Paragraph(params JsonNode[] content) => new() { ["type"] = "paragraph", ["content"] = new JsonArray(content) };

        private static JsonObject Run(string text, params string[] marks)
        {
            var run = new JsonObject { ["text"] = text };
            if (marks.Length > 0)
                run["marks"] = new JsonArray(marks.Select(m => (JsonNode)m!).ToArray());
            return run;
        }

        private static JsonObject Cell(params JsonNode[] blocks) => new() { ["blocks"] = new JsonArray(blocks) };

        private static JsonObject Table(int rows, int columns) => new()
        {
            ["type"] = "table",
            ["header"] = false,
            ["rows"] = new JsonArray(Enumerable.Range(0, rows)
                .Select(_ => (JsonNode)new JsonArray(Enumerable.Range(0, columns).Select(_ => (JsonNode)Cell(Paragraph(Run("x")))).ToArray())).ToArray())
        };

        private static string Stored(string asked, IReadOnlySet<Guid>? files = null)
        {
            var (stored, problem) = RichText.Normalize(asked, files ?? NoFiles);
            Assert.Null(problem);
            return stored!;
        }

        private static void Refused(string asked, IReadOnlySet<Guid>? files = null)
        {
            var (stored, problem) = RichText.Normalize(asked, files ?? NoFiles);
            Assert.NotNull(problem);
            Assert.Null(stored);
        }

        [Fact]
        public void A_plain_text_is_kept_as_plain_text_with_its_paragraphs_and_mentions()
        {
            var plain = $"First line\nsecond line <@{Ayse}>\n\nAnother paragraph";
            Assert.Equal(plain, Stored(plain));
            Assert.Equal(new[] { Ayse }, RichText.MentionsOf(plain));
            Assert.Equal("First line\nsecond line @Ayşe Kaya\nAnother paragraph", RichText.PlainOf(plain, Names));
        }

        [Fact]
        public void A_document_of_plain_paragraphs_is_kept_as_the_same_plain_text()
        {
            var asked = Doc(Paragraph(Run("Hello "), new JsonObject { ["mention"] = Can.ToString() }), Paragraph(Run("Bye")));
            Assert.Equal($"Hello <@{Can}>\n\nBye", Stored(asked));
        }

        [Fact]
        public void A_styled_document_is_written_in_one_form()
        {
            // Two runs of the same look are one; marks in one order; a new line inside a run is a line break.
            var asked = Doc(new JsonObject { ["type"] = "heading", ["level"] = 2, ["content"] = new JsonArray(Run("Title")) },
                Paragraph(Run("bo", "i", "b"), Run("ld", "b", "i"), Run("one\ntwo")));
            var stored = Stored(asked);
            Assert.True(RichText.IsDocument(stored));
            var again = Stored(stored);
            Assert.Equal(stored, again);
            var content = JsonNode.Parse(stored)!["blocks"]![1]!["content"]!.AsArray();
            Assert.Equal("bold", content[0]!["text"]!.GetValue<string>());
            Assert.Equal("[\"b\",\"i\"]", content[0]!["marks"]!.ToJsonString());
            Assert.Equal(true, content[2]!["br"]!.GetValue<bool>());
        }

        [Fact]
        public void An_empty_text_is_nothing()
        {
            foreach (var asked in new[] { "   ", Doc(Paragraph()) })
            {
                var (stored, problem) = RichText.Normalize(asked, NoFiles);
                Assert.Null(stored);
                Assert.Null(problem);
            }
        }

        [Fact]
        public void What_a_document_may_not_hold_is_refused()
        {
            Refused(Doc(new JsonObject { ["type"] = "script", ["text"] = "alert(1)" }));
            Refused(Doc(Paragraph(Run("x", "blink"))));
            Refused(Doc(Paragraph(new JsonObject { ["text"] = "click", ["link"] = "javascript:alert(1)" })));
            Refused(Doc(Paragraph(new JsonObject { ["text"] = "x", ["style"] = "color:red" })));
            Refused(Doc(new JsonObject { ["type"] = "heading", ["level"] = 4, ["content"] = new JsonArray() }));
            Refused(Doc(new JsonObject { ["type"] = "panel", ["tone"] = "purple", ["blocks"] = new JsonArray() }));
            Refused("{\"v\":2,\"blocks\":[]}");
            Refused("{\"v\":1,\"blocks\":[");
            Assert.Null(RichText.Normalize(Doc(Paragraph(new JsonObject { ["text"] = "mail", ["link"] = "mailto:a@example.com" })), NoFiles).Problem);
        }

        [Fact]
        public void Its_limits_hold()
        {
            JsonObject Nested(int depth) => depth == 0 ? Paragraph(Run("deep"))
                : new JsonObject { ["type"] = "quote", ["blocks"] = new JsonArray(Nested(depth - 1)) };
            Assert.Null(RichText.Normalize(Doc(Nested(5)), NoFiles).Problem);
            Refused(Doc(Nested(6)));
            Assert.Null(RichText.Normalize(Doc(Table(50, 20)), NoFiles).Problem);
            Refused(Doc(Table(51, 1)));
            Refused(Doc(Table(1, 21)));
            Refused(new string('x', RichText.MaxLength + 1));
        }

        [Fact]
        public void An_image_is_one_of_the_ticket_s_own_pictures()
        {
            var asked = Doc(new JsonObject { ["type"] = "image", ["file"] = Picture.ToString() });
            Refused(asked);
            var stored = Stored(asked, new HashSet<Guid> { Picture });
            Assert.Equal(new[] { Picture }, RichText.FilesOf(stored));
            // A copy without the ticket's files shows none of them.
            Assert.Null(RichText.KeepImages(stored, NoFiles));
        }

        [Fact]
        public void Mentions_and_words_are_found_in_tables_lists_and_code()
        {
            var table = new JsonObject
            {
                ["type"] = "table",
                ["header"] = true,
                ["rows"] = new JsonArray(new JsonArray(Cell(Paragraph(Run("Owner"))), Cell(Paragraph(new JsonObject { ["mention"] = Ayse.ToString() }))))
            };
            var list = new JsonObject
            {
                ["type"] = "list",
                ["style"] = "check",
                ["items"] = new JsonArray(new JsonObject { ["checked"] = true, ["blocks"] = new JsonArray(Paragraph(Run("Ask "), new JsonObject { ["mention"] = Can.ToString() })) })
            };
            var code = new JsonObject { ["type"] = "code", ["lang"] = "SQL", ["text"] = "SELECT citrine" };
            var stored = Stored(Doc(table, list, code));
            Assert.Equal(new[] { Ayse, Can }.Order(), RichText.MentionsOf(stored).Order());
            var plain = RichText.PlainOf(stored, Names);
            Assert.Contains("@Ayşe Kaya", plain);
            Assert.Contains("Ask @Can Demir", plain);
            Assert.Contains("SELECT citrine", plain);
            Assert.Equal("sql", JsonNode.Parse(stored)!["blocks"]![2]!["lang"]!.GetValue<string>());
        }
    }
}
