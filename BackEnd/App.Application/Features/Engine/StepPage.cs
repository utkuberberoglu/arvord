using App.Application.Features.Pages;
using App.Domain.Entities;
using System.Text.Json;

namespace App.Application.Features.Engine
{
    /// <summary>
    /// A field as a step's page shows it. Values travel by field GUID, never by name. Value is the
    /// stored JSON value (string "yyyy-MM-dd" for dates, numbers as numbers), null when empty.
    /// </summary>
    public record PageFieldDto
    {
        public Guid FieldId { get; set; }
        public string Label { get; set; } = string.Empty;
        public string DataType { get; set; } = string.Empty;
        /// <summary>ReadOnly, Editable or Required.</summary>
        public string Mode { get; set; } = string.Empty;
        public object? Value { get; set; }
        /// <summary>The process code sets its value (read-only; what the browser sends is ignored).</summary>
        public bool IsComputed { get; set; }
        /// <summary>The process code lists its choices (GET …/Lookups/{fieldId}?q=).</summary>
        public bool HasLookup { get; set; }
        /// <summary>A Table field: its columns in order (Value is then a list of rows, column GUID -> value).</summary>
        public List<PageColumnDto> Columns { get; set; } = new();
    }

    public record PageColumnDto
    {
        public Guid FieldId { get; set; }
        public string Label { get; set; } = string.Empty;
        public string DataType { get; set; } = string.Empty;
        /// <summary>
        /// SDK 1.17: each row's cell is chosen from the process code's list (the same Lookups endpoint, by this column's Id);
        /// a choice's fills keyed by the row's other columns go into that row.
        /// </summary>
        public bool HasLookup { get; set; }
        /// <summary>SDK 1.17: the process code sets this column in every row - read-only in an editable table; what is typed is ignored.</summary>
        public bool IsComputed { get; set; }
    }

    /// <summary>
    /// A step's page as the browser gets it: the page folder's HTML reduced to the fields this step
    /// shows (a field hidden on the step is not in it, so its data never reaches the browser), and the
    /// page's own style and script if it has them.
    /// </summary>
    public record PageDto
    {
        public string Html { get; set; } = string.Empty;
        public string? StyleUrl { get; set; }
        public string? ScriptUrl { get; set; }
        /// <summary>Names in the HTML that match no field of the process (shown to the page's author).</summary>
        public List<string> UnknownFields { get; set; } = new();
    }

    public record PageActionDto
    {
        public Guid ActionId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>The page of a step: the fields it shows (the ones with a rule for that step), in field order.</summary>
    public static class StepPage
    {
        /// <summary>
        /// The fields the step shows as the page rules decided (PageState: the step's modes narrowed by
        /// the process code); a field hidden there is not in the list, so its value never leaves the server.
        /// </summary>
        public static List<PageFieldDto> Fields(TemplateWorkflow design, PageState state, FormValues values) =>
            design.TemplateWorkflowFields
                .Where(f => !f.Isdeleted && f.Parentfieldid is null && state.Modes.ContainsKey(f.Id))
                .OrderBy(f => f.Sortorder)
                .Select(f => new PageFieldDto
                {
                    FieldId = f.Id,
                    Label = f.Label,
                    DataType = f.Datatype,
                    Mode = state.Modes[f.Id],
                    Value = values.Get(f.Id) is JsonElement value ? FormValues.ForScreen(f.Datatype, value) : null,
                    IsComputed = state.Computed.Contains(f.Id),
                    HasLookup = state.Lookups.Contains(f.Id),
                    Columns = Columns(design, f, state)
                })
                .ToList();

        /// <summary>
        /// A Table field's columns in order (empty for other fields); state: how the page rules left them (a column's
        /// [Lookup], a column the code computes - SDK 1.17), none when the page is only drawn (a submitted step).
        /// </summary>
        public static List<PageColumnDto> Columns(TemplateWorkflow design, TemplateWorkflowField field, PageState? state = null) =>
            field.Datatype != FieldDataTypes.Table
                ? []
                : design.TemplateWorkflowFields
                    .Where(c => c.Parentfieldid == field.Id && !c.Isdeleted)
                    .OrderBy(c => c.Sortorder)
                    .Select(c => new PageColumnDto
                    {
                        FieldId = c.Id,
                        Label = c.Label,
                        DataType = c.Datatype,
                        HasLookup = state?.Lookups.Contains(c.Id) == true,
                        IsComputed = state?.ComputedColumns.Contains(c.Id) == true
                    })
                    .ToList();

        /// <summary>The actions offered on this visit of the step (first time or again).</summary>
        public static List<PageActionDto> Actions(TemplateWorkflowStep step, bool revisit) =>
            step.TemplateWorkflowStepActions
                .Where(a => a.ShownOn(revisit))
                .OrderBy(a => a.Sortorder)
                .Select(a => new PageActionDto { ActionId = a.Id, Name = a.Actionname })
                .ToList();


        /// <summary>
        /// The page for the fields this step shows, from its parts (a page folder's or a design version's;
        /// no HTML: the automatic page), filtered by PageHtml - hidden fields removed, names tied to GUIDs,
        /// unplaced fields added at the end.
        /// </summary>
        public static PageDto Page(PageParts parts, TemplateWorkflow design, Guid stepId, IReadOnlyList<PageFieldDto> fields)
        {
            var topLevel = design.TemplateWorkflowFields
                .Where(f => !f.Isdeleted && f.Parentfieldid is null)
                .OrderBy(f => f.Sortorder)
                .Select(f => (f.Id, f.Code))
                .ToList();
            return Page(parts.Html, parts.StyleUrl, parts.ScriptUrl, topLevel, stepId, fields);
        }

        /// <summary>The same from the page's parts (StyleUrl/ScriptUrl null: none).</summary>
        public static PageDto Page(string? html, string? styleUrl, string? scriptUrl, IReadOnlyList<(Guid Id, string Code)> topLevel, Guid stepId, IReadOnlyList<PageFieldDto> fields)
        {
            var codes = topLevel.GroupBy(f => f.Code, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
            var (filtered, unknown) = PageHtml.ForStep(html ?? PageHtml.Automatic(topLevel.Select(f => f.Code)), codes, fields.Select(f => f.FieldId).ToHashSet(), topLevel, stepId);
            return new PageDto { Html = filtered, StyleUrl = styleUrl, ScriptUrl = scriptUrl, UnknownFields = unknown };
        }

        /// <summary>Request values arrive as JSON; the engine reads them as JSON elements.</summary>
        public static Dictionary<Guid, JsonElement>? Values(Dictionary<Guid, object?>? values) =>
            values?.ToDictionary(v => v.Key, v => v.Value is JsonElement element ? element : JsonSerializer.SerializeToElement(v.Value));
    }
}
