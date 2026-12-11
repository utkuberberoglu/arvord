namespace App.Domain.Options
{
    /// <summary>
    /// The chat's settings - the customer's ("Chat" in appsettings.json; the defaults here apply without it).
    /// </summary>
    public class ChatOption
    {
        public const string Key = "Chat";
        /// <summary>The longest message, in characters.</summary>
        public int MaxMessageLength { get; set; } = 10000;
        /// <summary>
        /// How many days messages are kept; a thread goes as a whole once its last message is older (with its attachments,
        /// reactions and earlier texts). Not set: kept - the period is the customer's, by their law, never the product's.
        /// </summary>
        public int? RetentionDays { get; set; }
        /// <summary>A person online who has done nothing on any page for this many minutes shows as Away.</summary>
        public int AwayMinutes { get; set; } = 10;
    }
}
