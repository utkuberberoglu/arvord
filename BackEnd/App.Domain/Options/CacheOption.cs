namespace App.Domain.Options
{
    /// <summary>
    /// How much the API keeps in memory of what every request shares - the customer's settings ("Cache" in appsettings.json;
    /// the defaults here apply without it).
    /// </summary>
    public class CacheOption
    {
        public const string Key = "Cache";

        /// <summary>
        /// How many saved process versions' contents are kept read, the most recently used (each is read again from the
        /// database when it is needed after it went). A version's content is about as large as its design: tens to hundreds
        /// of KB.
        /// </summary>
        public int Versions { get; set; } = 200;
    }
}
