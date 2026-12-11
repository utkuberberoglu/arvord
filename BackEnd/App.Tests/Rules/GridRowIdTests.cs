using App.Application.Features.Engine;
using App.Application.Features.Processes;
using App.Domain.Entities;
using App.Sdk;
using System.Text.Json;

namespace App.Tests.Rules
{
    /// <summary>
    /// A grid row's Id (SDK 1.18; docs/processes/form-and-fields.md "A grid row's Id", the rules in one place: FormValues): only a
    /// grid whose row class has [RowId] carries one, stored in the row under "id". Taken from a page, a row keeps the Id it was
    /// sent with only when this process's stored rows of that grid have it, and only once - a new row, a made-up or another
    /// process's Id, a repeat get a new one. Set by process code, the Id is the code's; an empty or repeated one gets a new Id,
    /// written back on the row. A list from elsewhere (a sub-process's start form, [Defaults], a lookup's fill of the whole
    /// list) gets new Ids. A grid without [RowId] stores its rows exactly as before.
    /// </summary>
    public sealed class GridRowIdTests
    {
        private const string CrewId = "1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d";
        private const string NameId = "2b3c4d5e-6f7a-4b8c-9d0e-1f2a3b4c5d6e";
        private static readonly Guid Crew = Guid.Parse(CrewId);
        private static readonly IReadOnlySet<Guid> Keyed = new HashSet<Guid> { Crew };
        private static readonly Dictionary<Guid, string> Editable = new() { [Crew] = FieldModes.Editable };

        private static readonly Dictionary<Guid, TemplateWorkflowField> ById = new TemplateWorkflowField[]
        {
            new() { Id = Crew, Code = "Crew", Label = "Crew", Datatype = FieldDataTypes.Table },
            new() { Id = Guid.Parse(NameId), Code = "Name", Label = "Name", Datatype = FieldDataTypes.Text, Parentfieldid = Crew }
        }.ToDictionary(f => f.Id);

        private static Dictionary<Guid, JsonElement> Sent(params (Guid? Id, string Name)[] rows) => new()
        {
            [Crew] = JsonSerializer.SerializeToElement(rows.Select(r => r.Id is Guid id
                ? new Dictionary<string, object?> { ["id"] = id, [NameId] = r.Name }
                : new Dictionary<string, object?> { [NameId] = r.Name }))
        };

        // Each stored row's Id (null: none) and name, in order.
        private static List<(Guid? Id, string? Name)> Stored(FormValues values) =>
            values.Get(Crew)!.Value.EnumerateArray()
                .Select(r => (r.TryGetProperty("id", out var id) ? id.GetGuid() : (Guid?)null, r.TryGetProperty(NameId, out var name) ? name.GetString() : null))
                .ToList();

        private static readonly CompiledProcess Code = new()
        {
            FormType = typeof(CrewForm),
            Fields = new Dictionary<Guid, System.Reflection.PropertyInfo> { [Crew] = typeof(CrewForm).GetProperty(nameof(CrewForm.Crew))! },
            RowIdTables = Keyed
        };

        [Fact]
        public void A_row_from_a_page_keeps_its_id_only_when_this_processs_grid_has_it_and_only_once()
        {
            var values = FormValues.Parse(null);
            var forged = Guid.NewGuid();

            // A start: nothing is stored yet - every row gets a new Id, whatever it was sent with.
            Assert.Empty(values.Accept(Editable, ById, Sent((forged, "Ann"), (null, "Bob")), null, Keyed));
            var first = Stored(values);
            Assert.Equal(new[] { "Ann", "Bob" }, first.Select(r => r.Name));
            Assert.All(first, r => Assert.NotNull(r.Id));
            Assert.DoesNotContain(first, r => r.Id == forged);
            Assert.NotEqual(first[0].Id, first[1].Id);
            var (ann, bob) = (first[0].Id!.Value, first[1].Id!.Value);

            // A later step: the stored Ids are kept, edited and in another order; a repeat, an Id the grid never had, a row without
            // one get new Ids; a row left empty is no row - its Id goes with it.
            var empty = new Dictionary<Guid, JsonElement>
            {
                [Crew] = JsonSerializer.SerializeToElement(new object[]
                {
                    new Dictionary<string, object?> { ["id"] = bob, [NameId] = "Bob 2" },
                    new Dictionary<string, object?> { ["id"] = ann, [NameId] = "Ann" },
                    new Dictionary<string, object?> { ["id"] = ann, [NameId] = "Ann's copy" },
                    new Dictionary<string, object?> { ["id"] = forged, [NameId] = "Eve" },
                    new Dictionary<string, object?> { [NameId] = "New" },
                    new Dictionary<string, object?> { ["id"] = bob }
                })
            };
            Assert.Empty(values.Accept(Editable, ById, empty, null, Keyed));

            var next = Stored(values);
            Assert.Equal(new[] { "Bob 2", "Ann", "Ann's copy", "Eve", "New" }, next.Select(r => r.Name));
            Assert.Equal(bob, next[0].Id);
            Assert.Equal(ann, next[1].Id);
            Assert.Equal(5, next.Select(r => r.Id).Distinct().Count());
            Assert.DoesNotContain(next.Skip(2), r => r.Id == ann || r.Id == bob || r.Id == forged);
            // The Id goes first in the stored row.
            Assert.StartsWith("{\"id\":", values.Get(Crew)!.Value[0].GetRawText(), StringComparison.Ordinal);
        }

        [Fact]
        public void Code_keeps_the_ids_it_sets_and_a_row_without_one_or_with_a_repeat_gets_a_new_one_written_back()
        {
            var values = FormValues.Parse(null);
            var mine = Guid.NewGuid();
            var form = new CrewForm { Crew = [new() { RowId = mine, Name = "Ann" }, new() { Name = "Bob" }, new() { RowId = mine, Name = "Copy" }] };

            values.FromForm(Code, form, ById);

            var stored = Stored(values);
            Assert.Equal(mine, stored[0].Id);
            Assert.Equal(3, stored.Select(r => r.Id).Distinct().Count());
            // Written back: the code that runs next (the step's Post-work after an action's code) sees the same Ids.
            Assert.Equal(stored.Select(r => r.Id!.Value), form.Crew.Select(r => r.RowId));
            // Read back as the row class's RowId.
            Assert.Equal(stored.Select(r => r.Id!.Value), ((CrewForm)values.ToForm(Code)).Crew!.Select(r => r.RowId));
        }

        [Fact]
        public void A_list_from_elsewhere_gets_new_ids_and_the_rows_given_are_not_changed()
        {
            var mine = Guid.NewGuid();
            List<CrewLine> Given() => [new() { RowId = mine, Name = "Ann" }];

            // A sub-process's start form, [Defaults]: FromForm with new Ids.
            var form = new CrewForm { Crew = Given() };
            var started = FormValues.Parse(null);
            started.FromForm(Code, form, ById, newRowIds: true);
            Assert.NotEqual(mine, Stored(started)[0].Id);
            Assert.Equal(mine, form.Crew[0].RowId);

            // A lookup's fill of the whole list (TrySet).
            var filled = FormValues.Parse(null);
            Assert.True(filled.TrySet(ById[Crew], Given(), ById));
            Assert.NotEqual(mine, Stored(filled)[0].Id);
            Assert.NotNull(Stored(filled)[0].Id);
        }

        [Fact]
        public void A_grid_without_a_row_id_stores_its_rows_exactly_as_before()
        {
            var plain = new CompiledProcess
            {
                FormType = typeof(PlainForm),
                Fields = new Dictionary<Guid, System.Reflection.PropertyInfo> { [Crew] = typeof(PlainForm).GetProperty(nameof(PlainForm.Crew))! }
            };
            var expected = $$"""[{"{{NameId}}":"Ann"}]""";

            // From a page (no row-Id grids given, as for a process without [RowId]): an "id" sent is dropped.
            var taken = FormValues.Parse(null);
            taken.Accept(Editable, ById, Sent((Guid.NewGuid(), "Ann")));
            Assert.Equal(expected, taken.Get(Crew)!.Value.GetRawText());
            // From code and from a fill: no "id" is written.
            var coded = FormValues.Parse(null);
            coded.FromForm(plain, new PlainForm { Crew = [new() { Name = "Ann" }] }, ById);
            Assert.Equal(expected, coded.Get(Crew)!.Value.GetRawText());
            var filled = FormValues.Parse(null);
            Assert.True(filled.TrySet(ById[Crew], new List<PlainLine> { new() { Name = "Ann" } }, ById));
            Assert.Equal(expected, filled.Get(Crew)!.Value.GetRawText());
            // Stored rows written before read and write back byte for byte.
            var before = $$"""{"{{CrewId}}":[{"{{NameId}}":"Ann"},{"{{NameId}}":"Bob"}]}""";
            var again = FormValues.Parse(before);
            again.FromForm(plain, again.ToForm(plain), ById);
            Assert.Equal(before, again.ToJson());
        }

        [Fact]
        public void A_row_id_is_one_guid_property_with_a_setter()
        {
            Assert.Equal(nameof(CrewLine.RowId), FormValues.RowIdOf(typeof(CrewLine))?.Name);
            Assert.Null(FormValues.RowIdOf(typeof(PlainLine)));
            Assert.Null(FormValues.RowIdOf(typeof(TextIdLine)));
        }

        public sealed class CrewForm
        {
            [Field(CrewId)] public List<CrewLine>? Crew { get; set; }
        }

        public sealed class CrewLine
        {
            [RowId] public Guid RowId { get; set; }
            [Field(NameId)] public string? Name { get; set; }
        }

        public sealed class PlainForm
        {
            [Field(CrewId)] public List<PlainLine>? Crew { get; set; }
        }

        public sealed class PlainLine
        {
            [Field(NameId)] public string? Name { get; set; }
        }

        public sealed class TextIdLine
        {
            [RowId] public string? RowId { get; set; }
        }
    }
}
