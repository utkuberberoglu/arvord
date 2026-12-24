using App.Application.Texts;
using System.Globalization;
using System.Text.RegularExpressions;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// A ticket's key as people write it: its project's code and its number, "ERP-12". The key is never stored
    /// (Projects.Code + ProjectTickets.Number); this is the one place that builds and reads it. A code holds no "-"
    /// (CHECK in the database), so the last "-" separates the two.
    /// </summary>
    public static class TicketKeys
    {
        public static string Of(string projectCode, int number) => $"{projectCode}-{number.ToString(CultureInfo.InvariantCulture)}";

        public static bool TryParse(string? key, out string projectCode, out int number)
        {
            projectCode = string.Empty;
            number = 0;
            var text = key?.Trim() ?? string.Empty;
            var dash = text.LastIndexOf('-');
            if (dash <= 0 || dash == text.Length - 1)
                return false;
            if (!int.TryParse(text[(dash + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out number) || number <= 0)
                return false;
            projectCode = text[..dash];
            return true;
        }

        // Letters and digits, a letter first; ten at most (the column), no "-" (the key is CODE-number).
        private static readonly Regex CodePattern = new("^[A-Z][A-Z0-9]{0,9}$", RegexOptions.CultureInvariant);

        /// <summary>A project code as it is kept: trimmed, in capitals.</summary>
        public static string NormalizeCode(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

        /// <summary>Why a (normalized) project code cannot be used, or null.</summary>
        public static string? CodeProblem(string code) =>
            CodePattern.IsMatch(code) ? null : Text.Of("projects.codeShape");

        // A key inside a text: a code's shape, "-", a number; not part of a longer word or number ("feature/erp-12-login" names ERP-12).
        private static readonly Regex InText = new(@"(?<![A-Za-z0-9])([A-Za-z][A-Za-z0-9]{0,9})-([1-9][0-9]{0,8})(?![0-9])", RegexOptions.CultureInvariant);

        /// <summary>
        /// The keys a text names (a commit's message, a branch's name, a request's title), in capitals as keys are kept, each once, at most
        /// 20 - whether a ticket has the key is the caller's question (IProjectAccess.FindTicket).
        /// </summary>
        public static List<string> In(string? text) =>
            string.IsNullOrEmpty(text) ? []
                : InText.Matches(text).Select(m => $"{m.Groups[1].Value.ToUpperInvariant()}-{m.Groups[2].Value}").Distinct().Take(20).ToList();
    }
}
