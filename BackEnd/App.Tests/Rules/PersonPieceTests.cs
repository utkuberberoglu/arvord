using App.Application.Features.Designer;
using App.Application.Features.Engine;
using App.Application.Features.PageDesigner;
using App.Tests.Code.Decisions;
using CleanApp.API.Extensions;

namespace App.Tests.Rules
{
    /// <summary>
    /// The page designer's person pieces (owner's request 2026-12-02; docs/processes/choices-and-values.md "Who started and who
    /// acts"): Started by and Acting person are read-only Reference fields whose value - the person's name shown, their Id kept -
    /// comes from a [FieldDefault] the designer writes once in plain words: who started, written once; who acts, written again on
    /// every step and found through the organization, so a timer, a schedule or sub-processes - no person - give nothing and the
    /// field keeps the person it had. The designer reads the code back to know a piece and whose person it gives (a Dropdown of
    /// people reads who started the same way, but has its choices: it is no piece). Written to a table, a piece's line is a
    /// Dropdown's.
    /// </summary>
    public sealed class PersonPieceTests
    {
        private static readonly Guid Field = Guid.Parse("4c1f6a2e-8b3d-4e57-9a10-2f6d5c8b7e31");

        private static ProcessClassNames Names(string file) => new("App.Processes.Leaves", "LeavesProcess", "LeavesFormData", file);

        private static List<string> Lines(string text) => text.Split('\n').Select(l => l.Trim()).ToList();

        [Fact]
        public void Started_by_is_the_person_who_started_written_once()
        {
            var text = DataCode.PersonPiece(Names("StartedBy"), DataCatalog.People.Initiator, Field, "Started by");

            var lines = Lines(text);
            Assert.Contains($"[FieldDefault(\"{Field}\")] // the field's Id: \"Started by\"", lines);
            Assert.Contains("public Reference? StartedByValue(PageRequest<LeavesFormData> request)", lines);
            var body = lines.IndexOf("var person = request.Context.Initiator;");
            Assert.True(body > 0, "the person is who started");
            Assert.Equal("return new Reference(person.Id, person.Name);", lines[body + 1]);
            Assert.Contains(lines, l => l.Contains("Written once, at the start", StringComparison.Ordinal));
            // The same text as "Read from a table" → a person writes for it (one path).
            var column = DataCatalog.PersonColumns.Single(c => c.Name == DataCatalog.People.Itself);
            Assert.Equal(FieldDataTypes.Reference, column.FieldType);
            Assert.Equal(text, DataCode.PersonValue(Names("StartedBy"), DataCatalog.People.Initiator, Field, "Started by", column, "Reference", refresh: false));

            var read = Assert.Single(LookupCode.People(text));
            Assert.Equal((Field, DataCatalog.People.Initiator), (read.Key, read.Value));
        }

        [Fact]
        public void Acting_person_is_who_acts_on_every_step_and_nobody_when_no_person_acts()
        {
            var text = DataCode.PersonPiece(Names("ActingPerson"), DataCatalog.People.Actor, Field, "Acting person");

            var lines = Lines(text);
            Assert.Contains($"[FieldDefault(\"{Field}\", Refresh = true)] // the field's Id: \"Acting person\"", lines);
            var body = lines.FindIndex(l => l.StartsWith("var person = ", StringComparison.Ordinal));
            Assert.Equal("var person = request.Context.Organization.FindPerson(request.Context.Actor.Id); // nobody when a timer, a schedule or sub-processes act",
                lines[body]);
            Assert.Equal("return person is null ? null : new Reference(person.Id, person.Name); // nobody: the field keeps the person it had", lines[body + 1]);

            var read = Assert.Single(LookupCode.People(text));
            Assert.Equal((Field, DataCatalog.People.Actor), (read.Key, read.Value));
        }

        [Fact]
        public void A_dropdown_of_people_is_no_piece_and_a_pieces_line_in_the_post_work_is_a_dropdowns()
        {
            // A Dropdown of User: its read-only value reads who started as a piece does, and it has its choices - the designer leaves
            // a field with a [Lookup] out of the pieces (IProcessCodeWriter.PersonFields).
            var users = DataCatalog.Find("User")!;
            var dropdown = DataCode.Picker(Names("Decider"), users, Field, "Decider", ["FirstName", "LastName"], []);
            Assert.Equal(DataCatalog.People.Initiator, LookupCode.People(dropdown)[Field]);
            Assert.Contains(Field, LookupCode.Fields(dropdown));
            // Another read-only value is no piece.
            Assert.Empty(LookupCode.People(DataCode.PersonValue(Names("StarterName"), DataCatalog.People.Initiator, Field, "Starter name",
                DataCatalog.PersonColumns.Single(c => c.Name == "Name"), "string", refresh: false)));

            // Written to a column that points to User: the Dropdown's line - the Id, the stored one kept when the field is empty.
            Assert.Equal("timeOff.EmployeeId = request.Form.StartedBy?.Id ?? timeOff.EmployeeId;",
                DataCode.PostWorkLine("StartedBy", FieldDataTypes.Reference, typeof(TimeOff).GetProperty(nameof(TimeOff.EmployeeId))!, "timeOff"));
        }
    }
}
