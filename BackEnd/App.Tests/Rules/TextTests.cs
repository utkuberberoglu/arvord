using App.Application.Texts;
using App.Testing;
using System.Text.RegularExpressions;

namespace App.Tests.Rules
{
    /// <summary>
    /// The server's sentences in the company's language (2026-12-06, App.Application/Texts): every language has English's keys, each with
    /// the same {places}; every key the code names (Text.Of("...") in App.Application, App.Persistence and WebApp.API) is one of English's;
    /// Of says the call's language's words, English for another one, and fills the places.
    /// </summary>
    public sealed partial class TextTests
    {
        private static List<string> Places(string text) => PlaceOf().Matches(text).Select(m => m.Groups[1].Value).Order().ToList();

        [Fact]
        public void Every_language_has_Englishs_keys_with_the_same_places()
        {
            var english = Text.Languages["en"];
            Assert.Contains("tr", Text.Languages.Keys);
            foreach (var (language, words) in Text.Languages)
            {
                Assert.Equal(english.Keys.Order(), words.Keys.Order());
                foreach (var (key, said) in english)
                    Assert.True(Places(words[key]).SequenceEqual(Places(said)), $"{language}: {key} has other places");
            }
        }

        [Fact]
        public void Every_key_the_code_names_is_Englishs()
        {
            var backEnd = Path.GetDirectoryName(Path.GetDirectoryName(TestServers.ApiSettingsFile()))!;
            var missing = new List<string>();
            foreach (var project in new[] { "App.Application", "App.Persistence", "WebApp.API" })
                foreach (var file in Directory.EnumerateFiles(Path.Combine(backEnd, project), "*.cs", SearchOption.AllDirectories)
                    .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")))
                    foreach (Match key in KeyOf().Matches(File.ReadAllText(file)))
                        if (!Text.Languages["en"].ContainsKey(key.Groups[1].Value))
                            missing.Add($"{Path.GetFileName(file)}: {key.Groups[1].Value}");
            Assert.Empty(missing);
        }

        // A key made from data has no Text.Of("...") the test above reads: the audit log's kinds ("audit.kinds.<Table>").
        [Fact]
        public void Every_audited_table_has_its_kinds_words() =>
            Assert.All(App.Application.Features.Audit.AuditAreas.Tables, t => Assert.NotNull(Text.Find("audit.kinds." + t.Table)));

        [Fact]
        public void Of_says_the_calls_language_and_fills_the_places()
        {
            var was = Text.Language;
            try
            {
                Text.Language = "en";
                Assert.Equal("Process not found.", Text.Of("common.processNotFound"));
                Text.Language = "tr";
                Assert.Equal("Süreç bulunamadı.", Text.Of("common.processNotFound"));
                Text.Language = "xx"; // a language without words: English
                Assert.Equal("Process not found.", Text.Of("common.processNotFound"));
                Assert.Equal("no.such.key", Text.Of("no.such.key"));
            }
            finally
            {
                Text.Language = was;
            }
        }

        [GeneratedRegex(@"\{(\w+)\}")]
        private static partial Regex PlaceOf();

        [GeneratedRegex(@"Text\.Of\(\s*""([^""]+)""")]
        private static partial Regex KeyOf();
    }
}
