namespace App.Domain.Options
{
    /// <summary>
    /// The work tracker's settings - the customer's ("Tickets" in appsettings.json; the defaults here apply without it).
    /// </summary>
    public class TicketOption
    {
        public const string Key = "Tickets";
        /// <summary>
        /// On a board without an active sprint, a finished ticket stays in its column for this many days after it was
        /// last changed; older ones are found in the ticket list.
        /// </summary>
        public int DoneDaysOnBoard { get; set; } = 14;
    }
}
