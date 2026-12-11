using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace App.Application.Features.Designer
{
    /// <summary>
    /// Readable C# names from display names ("Yönetici Onayı" -> "YoneticiOnayi"): field codes, process
    /// folders and classes, condition methods. Names only help reading the code; the tie between code
    /// and design is always the GUID. The one place for this rule.
    /// </summary>
    public static partial class CodeNames
    {
        public static string Identifier(string text, string fallback)
        {
            var ascii = new StringBuilder();
            foreach (var c in text.Normalize(NormalizationForm.FormD))
            {
                var mapped = c switch { 'ı' => 'i', 'İ' => 'I', 'ş' => 's', 'Ş' => 'S', 'ğ' => 'g', 'Ğ' => 'G', _ => c };
                if (CharUnicodeInfo.GetUnicodeCategory(mapped) != UnicodeCategory.NonSpacingMark)
                    ascii.Append(mapped);
            }
            var words = NonWord().Split(ascii.ToString()).Where(w => w.Length > 0);
            var name = string.Concat(words.Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
            if (name.Length == 0)
                return fallback;
            return char.IsDigit(name[0]) ? $"{fallback[0]}{name}" : name;
        }

        /// <summary>Is this already a usable identifier (a field code typed by hand)?</summary>
        public static bool IsIdentifier(string text) => IdentifierPattern().IsMatch(text);

        [GeneratedRegex("[^A-Za-z0-9]+")]
        private static partial Regex NonWord();

        [GeneratedRegex("^[A-Za-z][A-Za-z0-9]*$")]
        private static partial Regex IdentifierPattern();
    }
}
