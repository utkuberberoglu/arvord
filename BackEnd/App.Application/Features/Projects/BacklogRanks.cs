namespace App.Application.Features.Projects
{
    /// <summary>
    /// The order of a project's tickets (ProjectTickets.BacklogRank): sparse numbers, so putting a ticket between two
    /// others changes one row. The backlog and a board column both show tickets in this order; tickets without a rank
    /// come after the ranked ones, by number. The one place for the arithmetic.
    /// </summary>
    public static class BacklogRanks
    {
        /// <summary>The distance between two neighbours after numbering (room for ten placements between them).</summary>
        public const long Step = 1024;

        /// <summary>The rank of a new last ticket.</summary>
        public static long After(long? last) => (last ?? 0) + Step;

        /// <summary>
        /// A rank between two neighbours; a missing one means the first or the last place. Null: there is no room left
        /// between them (the project's tickets are renumbered first).
        /// </summary>
        public static long? Between(long? above, long? below) => (above, below) switch
        {
            (null, null) => Step,
            (long a, null) => a + Step,
            (null, long b) => b - Step,
            (long a, long b) => b - a >= 2 ? a + (b - a) / 2 : null
        };

        /// <summary>Tickets in the order they are shown: the ranked ones by rank, the rest after them by number.</summary>
        public static IOrderedEnumerable<T> InOrder<T>(IEnumerable<T> tickets, Func<T, long?> rank, Func<T, int> number) =>
            tickets.OrderBy(t => rank(t) is null).ThenBy(t => rank(t) ?? 0).ThenBy(number);
    }
}
