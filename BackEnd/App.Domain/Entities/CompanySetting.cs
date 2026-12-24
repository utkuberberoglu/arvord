using System.ComponentModel.DataAnnotations;

namespace App.Domain.Entities
{
    /// <summary>
    /// The company's settings (2026-12-06, owner: "the language is chosen in the administration and everybody uses it"): one row,
    /// CompanyId, made at start when missing and never deleted; Administration → Company settings changes it. Language: the
    /// language every screen shows, one of Languages.All ("en" until an administrator chooses another). The code host (2026-12-10,
    /// README "To do" 6 G): which one the company uses (CodeHostKinds; null: none) and the secret its hooks are signed with, made by
    /// the server and kept protected (ICodeHostSecrets: the keys in App_Data, never in the audit log or the SDK).
    /// </summary>
    public class CompanySetting
    {
        /// <summary>The company's settings: the only row.</summary>
        public static readonly Guid CompanyId = new("3c8e1f52-7a4d-4b9e-a6c1-5d2f8e0b7a19");

        [Key]
        public Guid Id { get; set; }
        public string Language { get; set; } = Languages.English;
        public string? Codehostkind { get; set; }
        public string? Codehostsecret { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }

    /// <summary>
    /// The languages the screens can be shown in (2026-12-06): the code a language's file is named by (FrontEnd/ts/i18n/&lt;code&gt;.ts,
    /// English too) and the language's name in itself, as a language list shows it. A new language is a line here (the column's
    /// check follows it - a migration), and its file.
    /// </summary>
    public static class Languages
    {
        public const string English = "en";

        public static readonly IReadOnlyList<(string Code, string Name)> All =
        [
            (English, "English"),
            ("tr", "Türkçe")
        ];

        public static bool Has(string? code) => All.Any(l => l.Code == code);
    }
}
