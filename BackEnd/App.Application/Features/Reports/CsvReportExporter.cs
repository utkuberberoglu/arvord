using System.Text;

namespace App.Application.Features.Reports
{
    /// <summary>
    /// CSV (RFC 4180): a heading row, then the rows; a cell with a comma, a quote or a line break is quoted. UTF-8 with its
    /// byte order mark, so Excel reads Turkish letters right. Written cell by cell through a small buffer.
    /// </summary>
    public sealed class CsvReportExporter : IReportExporter
    {
        private static readonly Encoding Utf8WithMark = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

        public string Format => "CSV";
        public string ContentType => "text/csv";
        public string Extension => "csv";

        public async Task WriteAsync(ReportTable table, Stream to)
        {
            await using var text = new StreamWriter(to, Utf8WithMark, 16 * 1024, leaveOpen: true);
            await LineAsync(text, table.Labels);
            foreach (var row in table.Rows)
                await LineAsync(text, table.Columns.Select(c => table.Cell(row, c)));
        }

        private static async Task LineAsync(StreamWriter text, IEnumerable<string> cells)
        {
            var first = true;
            foreach (var cell in cells)
            {
                if (!first)
                    await text.WriteAsync(',');
                first = false;
                await text.WriteAsync(Quote(cell));
            }
            await text.WriteAsync("\r\n");
        }

        private static string Quote(string cell) =>
            cell.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + cell.Replace("\"", "\"\"") + "\"" : cell;
    }
}
