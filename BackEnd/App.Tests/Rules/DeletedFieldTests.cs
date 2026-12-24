using App.Application.Features.Designer;
using App.Application.Features.PageDesigner;
using App.Application.Features.Pages;
using Microsoft.CodeAnalysis.CSharp;

namespace App.Tests.Rules
{
    /// <summary>
    /// What the designer wrote for a deleted field goes with it (owner, 2026-12-02: "when a field is deleted, isn't the code behind
    /// it deleted too?"; docs/processes/form-and-fields.md "Deleting a field"): its element on a page - the line with it - and its
    /// element's rule in the designer's block of page.css (the block too when no rule is left), never the author's CSS around it
    /// nor another element; a Dropdown's line filling it, the choices still one expression. A new field of the same code then
    /// finds no place and no style of the old one.
    /// </summary>
    public sealed class DeletedFieldTests
    {
        private static readonly string Page = """
            <section class="bpm-section" data-bpm-section="" data-columns="2">
              <div class="bpm-grid">
                <bpm-field name="Days" data-bpm-id="d1ys" data-span="2"></bpm-field>
                <bpm-field name="Note" data-bpm-id="n0te"></bpm-field>
                <p class="bpm-text">Days are working days.</p>
              </div>
            </section>

            """.ReplaceLineEndings("\n");

        private const string Authors = ".bpm-page-root bpm-field[name=\"Days\"] { outline: 1px solid red; }";

        [Fact]
        public void A_deleted_fields_element_and_its_rule_leave_the_page_and_nothing_else_does()
        {
            var (html, ids) = PageHtml.WithoutField(Page, "days"); // a page names fields without case

            Assert.Equal(new[] { "d1ys" }, ids);
            Assert.Equal(Page.Replace("    <bpm-field name=\"Days\" data-bpm-id=\"d1ys\" data-span=\"2\"></bpm-field>\n", "", StringComparison.Ordinal), html);
            Assert.Equal(new[] { "Note" }, PageHtml.Names(html));
            Assert.Same(html, PageHtml.WithoutField(html, "Days").Html); // not on the page: the page as it is

            var rule = ".bpm-page-root [data-bpm-id=\"d1ys\"] { color: red; cursor: pointer; }\n";
            var css = $"{Authors}\n\n/* bpm:designer begin - written by the page designer; your own CSS goes outside this block */\n"
                + ".bpm-page-root { background: var(--color-canvas); }\n" + rule
                + ".bpm-page-root [data-bpm-id=\"n0te\"] { color: blue; }\n/* bpm:designer end */\n";

            // The element's rule goes, its hand-written declaration with it; the page's rule, another element's, the author's stay.
            Assert.Equal(css.Replace(rule, "", StringComparison.Ordinal), PageCss.WithoutRules(css, ids));
            Assert.Same(css, PageCss.WithoutRules(css, ["none"]));
            // The last rule gone: no block, the author's CSS as it was.
            var single = Authors + "\n\n/* bpm:designer begin */\n.bpm-page-root [data-bpm-id=\"n0te\"] { color: blue; }\n/* bpm:designer end */\n";
            Assert.Equal(Authors + "\n", PageCss.WithoutRules(single, ["n0te"]));
            Assert.Equal("", PageCss.WithoutRules("/* bpm:designer begin */\r\n" + rule.Replace("\n", "\r\n", StringComparison.Ordinal) + "/* bpm:designer end */\r\n", ids));

            // A new field of the same code: placed by nothing of the old one - at the end, as any field the page does not place.
            var again = Guid.NewGuid();
            var (shown, _) = PageHtml.ForStep(html, new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase) { ["Days"] = again, ["Note"] = Guid.NewGuid() },
                new HashSet<Guid> { again }, [(again, "Days")]);
            Assert.True(shown.IndexOf($"field=\"{again}\"", StringComparison.Ordinal) > shown.IndexOf("</section>", StringComparison.Ordinal));
            Assert.DoesNotContain("d1ys", shown, StringComparison.Ordinal);
        }

        [Fact]
        public void A_dropdowns_line_filling_a_deleted_field_goes_and_its_choices_stay_one_expression()
        {
            var names = new ProcessClassNames("App.Processes.Leaves", "LeavesProcess", "LeavesFormData", "Owner");
            var users = DataCatalog.Find("User")!;
            var picker = DataCode.Picker(names, users, Guid.Empty, "Owner", ["FirstName", "LastName"], [("Email", "Mail"), ("Username", "Login")])
                .ReplaceLineEndings("\n");
            static void Parses(string text) => Assert.Empty(CSharpSyntaxTree.ParseText(text).GetDiagnostics());
            Parses(picker);

            // The first fill, then the last one - whose ");" moves up: the choices as Picker writes them without fills.
            var withoutMail = DataCode.WithoutFill(picker, "Mail");
            Assert.NotNull(withoutMail);
            Assert.DoesNotContain("f.Mail", withoutMail, StringComparison.Ordinal);
            Assert.Contains(".Fill(f => f.Login, r.Username));", withoutMail, StringComparison.Ordinal);
            Parses(withoutMail);
            var withoutBoth = DataCode.WithoutFill(withoutMail, "Login");
            Assert.NotNull(withoutBoth);
            Assert.DoesNotContain(".Fill(", withoutBoth, StringComparison.Ordinal);
            Parses(withoutBoth);
            Assert.Equal(DataCode.Picker(names, users, Guid.Empty, "Owner", ["FirstName", "LastName"], []).ReplaceLineEndings("\n").Split('\n').Length,
                withoutBoth.Split('\n').Length);

            // No line of the field, or the line above the last one changed by hand: nothing changes.
            Assert.Null(DataCode.WithoutFill(picker, "Other"));
            Assert.Null(DataCode.WithoutFill(withoutMail.Replace("r.LastName)\n", "r.LastName) // mine\n", StringComparison.Ordinal), "Login"));
        }
    }
}
