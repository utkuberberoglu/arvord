using App.Application.Texts;
using App.Application.Contracts.Persistence;
using App.Application.Features.DataLists;
using App.Application.Features.Pages;
using App.Application.Features.ProcessStart;
using System.Globalization;
using System.Net;
using System.Text.Json;

namespace App.Application.Features.Reports
{
    /// <summary>
    /// The rows of a list as a downloadable table: its columns (row properties), their headings and the rows, as the
    /// screen read them (a column "OnLine" reads the property "onLine"). The one model every file format writes.
    /// </summary>
    public sealed class ReportTable(string title, IReadOnlyList<string> columns, IReadOnlyList<string> labels, IReadOnlyList<JsonElement> rows)
    {
        public string Title { get; } = title;
        public IReadOnlyList<string> Columns { get; } = columns;
        public IReadOnlyList<string> Labels { get; } = labels;
        public IReadOnlyList<JsonElement> Rows { get; } = rows;

        private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

        /// <summary>A command's or a list's answer (a list of objects) as the table's rows.</summary>
        public static ReportTable From(string title, IReadOnlyList<string> columns, IReadOnlyList<string>? labels, object? answer)
        {
            var json = answer is JsonElement element ? element : JsonSerializer.SerializeToElement(answer, Web);
            var rows = json.ValueKind == JsonValueKind.Array ? json.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.Object).ToList() : [];
            var headings = columns.Select((c, i) => labels is not null && i < labels.Count && labels[i].Length > 0 ? labels[i] : c).ToList();
            return new ReportTable(title, columns, headings, rows);
        }

        /// <summary>A cell as text: a record's text, a file's name, numbers in invariant form, yes/no, a date's day.</summary>
        public string Cell(JsonElement row, string column)
        {
            var name = column.Length > 0 ? char.ToLowerInvariant(column[0]) + column[1..] : column;
            if (!row.TryGetProperty(name, out var value) && !row.TryGetProperty(column, out value))
                return string.Empty;
            return value.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
                JsonValueKind.True => Text.Of("reports.yes"),
                JsonValueKind.False => Text.Of("reports.no"),
                JsonValueKind.Number => value.TryGetDecimal(out var number) ? number.ToString("0.##########", CultureInfo.InvariantCulture) : value.GetRawText(),
                JsonValueKind.String when value.TryGetDateTime(out var at) && value.GetString()!.Contains('T') => at.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                JsonValueKind.String => value.GetString() ?? string.Empty,
                JsonValueKind.Object when value.TryGetProperty("text", out var text) => text.ToString(),
                JsonValueKind.Object when value.TryGetProperty("name", out var file) => file.ToString(),
                _ => value.GetRawText()
            };
        }
    }

    /// <summary>
    /// One downloadable file format of a report. A new format (Excel, PDF) is a new class registered in the services -
    /// nothing else changes; the screens offer what is registered.
    /// </summary>
    public interface IReportExporter
    {
        /// <summary>Its name in the address and on the button ("CSV").</summary>
        string Format { get; }
        string ContentType { get; }
        string Extension { get; }

        /// <summary>
        /// Writes the file to the stream as its rows are turned into text, never whole in memory (found by the memory tests,
        /// 2026-11-05: a 3 MB report took 13 MB of the large object heap); only asynchronous writes (a response's body).
        /// </summary>
        Task WriteAsync(ReportTable table, Stream to);
    }

    /// <summary>A file to send: its table and the format that writes it, and its name; written straight to the download.</summary>
    public sealed record ReportFile(ReportTable Table, IReportExporter Exporter, string FileName)
    {
        public string ContentType => Exporter.ContentType;

        public Task WriteToAsync(Stream to) => Exporter.WriteAsync(Table, to);

        /// <summary>The file of a table in a format: named by its title (what a file name may not hold made "_") and today's day.</summary>
        public static ReportFile Of(ReportTable table, IReportExporter exporter)
        {
            var name = string.Concat(table.Title.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
            return new ReportFile(table, exporter, $"{(name.Length == 0 ? "report" : name)} {DateTime.UtcNow:yyyy-MM-dd}.{exporter.Extension}");
        }
    }

    /// <summary>A report page's list to download: the command that fills it, its columns and headings, the page's values.</summary>
    public record ExportReportRequest(string Command, List<string> Columns, List<string>? Labels, string Format,
        Dictionary<Guid, object?>? Values, Dictionary<string, JsonElement>? Args);

    public interface IReportExportService
    {
        /// <summary>The formats offered (the registered exporters).</summary>
        IReadOnlyList<string> Formats { get; }

        /// <summary>A list on a process's (report's) start page, by its command - the same gate as the page's commands.</summary>
        Task<ServiceResult<ReportFile>> ExportPageListAsync(Guid templateId, ExportReportRequest request);

        /// <summary>A list page ([DataList]) - the same gate as opening it.</summary>
        Task<ServiceResult<ReportFile>> ExportDataListAsync(Guid listId, string? format, string? filter, string? query);
    }

    /// <summary>
    /// Downloading what a page shows: the rows come from where the screen gets them (so who may download is who may see),
    /// the file from the exporter of the format asked for.
    /// </summary>
    public sealed class ReportExportService(
        IEnumerable<IReportExporter> exporters,
        IProcessStartService processStart,
        IDataListService dataLists,
        ITemplateWorkflowRepository templateRepository) : IReportExportService
    {
        private readonly List<IReportExporter> exporters = exporters.ToList();

        public IReadOnlyList<string> Formats => exporters.Select(e => e.Format).ToList();

        public async Task<ServiceResult<ReportFile>> ExportPageListAsync(Guid templateId, ExportReportRequest request)
        {
            if (Exporter(request.Format) is not { } exporter)
                return Fail(Text.Of("common.chooseFileFormat"));
            if (request.Columns is not { Count: > 0 })
                return Fail(Text.Of("reports.noColumns"));
            var answer = await processStart.CallAsync(templateId, request.Command, new PageCallRequest(request.Values, request.Args));
            if (answer.IsFail)
                return ServiceResult<ReportFile>.Fail(answer.ErrorMessage!, answer.Status);
            var title = (await templateRepository.GetByIdAsync(templateId))?.Name ?? Text.Of("reports.fileTitle");
            return File(exporter, ReportTable.From(title, request.Columns, request.Labels, answer.Data));
        }

        public async Task<ServiceResult<ReportFile>> ExportDataListAsync(Guid listId, string? format, string? filter, string? query)
        {
            if (Exporter(format) is not { } exporter)
                return Fail(Text.Of("common.chooseFileFormat"));
            var list = await dataLists.GetAsync(listId, filter, query, null);
            if (list.IsFail)
                return ServiceResult<ReportFile>.Fail(list.ErrorMessage!, list.Status);
            var data = list.Data;
            return File(exporter, ReportTable.From(data.Title, data.Columns, data.Labels, data.Rows));
        }

        private IReportExporter? Exporter(string? format) =>
            exporters.FirstOrDefault(e => e.Format.Equals(format, StringComparison.OrdinalIgnoreCase));

        private static ServiceResult<ReportFile> File(IReportExporter exporter, ReportTable table) =>
            ServiceResult<ReportFile>.Success(ReportFile.Of(table, exporter));

        private static ServiceResult<ReportFile> Fail(string message) => ServiceResult<ReportFile>.Fail(message, HttpStatusCode.BadRequest);
    }
}
