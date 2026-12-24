using App.Domain.Entities;
using System.Reflection;
using System.Text.RegularExpressions;

namespace App.Application.Texts
{
    /// <summary>
    /// The sentences the server says to people (a refusal, a problem, a page's words the server writes), in the company's language
    /// (2026-12-06, owner: the screens and the server in the language an administrator chooses; every language its own file, English
    /// too). The code names a sentence by its key - Text.Of("common.stepNotFound"), with places Text.Of(key, new { name }) filling
    /// "{name}" - and the language's words are in Texts/En/*.cs, Texts/Tr/*.cs (one file per area, the same keys in each; the test
    /// Rules/TextTests checks that every key the code names is there, in every language, with the same {places}). The language of a
    /// call is Text.Language, which the API sets for every request from the company's (UseCompanyLanguage); English elsewhere (a
    /// background job, a test of a rule). Logs and code stay English; process code's own sentences are the customer's.
    /// </summary>
    public static partial class Text
    {
        private static readonly AsyncLocal<string?> Asked = new();

        /// <summary>Every language's words by key: English and each other language, each joined from its area files.</summary>
        public static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Languages = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en"] = Join(En.Core.Words, En.Processes.Words, En.Company.Words),
            ["tr"] = Join(Tr.Core.Words, Tr.Processes.Words, Tr.Company.Words),
        };

        /// <summary>The language this call's sentences are said in ("en", "tr"); English when nothing set it.</summary>
        public static string Language
        {
            get => Asked.Value ?? App.Domain.Entities.Languages.English;
            set => Asked.Value = value;
        }

        /// <summary>
        /// The sentence of this key in the call's language (English for a key its words lack, the key itself when English lacks it too),
        /// its {name} places filled from values' properties of that name (new { name, count }).
        /// </summary>
        public static string Of(string key, object? values = null)
        {
            var said = Languages.TryGetValue(Language, out var words) && words.TryGetValue(key, out var found) ? found
                : Languages["en"].TryGetValue(key, out var english) ? english
                : key;
            if (values is null)
                return said;
            var given = values.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).ToDictionary(p => p.Name, p => p.GetValue(values));
            return Place().Replace(said, m => given.TryGetValue(m.Groups[1].Value, out var value) ? Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "" : m.Value);
        }

        /// <summary>The words of a key made from data (an audited table's kind, a column's name) in the call's language, or null when English has no such key.</summary>
        public static string? Find(string key) => Languages["en"].ContainsKey(key) ? Of(key) : null;

        // One language's area files as one dictionary; a key in two of them is a mistake (TextTests says which).
        private static IReadOnlyDictionary<string, string> Join(params IReadOnlyDictionary<string, string>[] parts)
        {
            var all = new Dictionary<string, string>();
            foreach (var part in parts)
                foreach (var (key, words) in part)
                    if (!all.TryAdd(key, words))
                        throw new InvalidOperationException($"The text key \"{key}\" is in two area files.");
            return all;
        }

        [GeneratedRegex(@"\{(\w+)\}")]
        private static partial Regex Place();
    }
}
