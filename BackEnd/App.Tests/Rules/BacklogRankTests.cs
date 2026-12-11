using App.Application.Features.Projects;

namespace App.Tests.Rules
{
    /// <summary>
    /// A project's ticket order (BackEnd/CLAUDE.md "Ticket tracking": sparse ranks; when no room is left the project's
    /// tickets are renumbered): putting a ticket between two others changes one row, a new one goes last, unranked
    /// tickets come after the ranked ones by number, and after renumbering there is room for ten placements between
    /// neighbours.
    /// </summary>
    public sealed class BacklogRankTests
    {
        [Fact]
        public void A_new_last_ticket_goes_one_step_after_the_last()
        {
            Assert.Equal(BacklogRanks.Step, BacklogRanks.After(null));
            Assert.Equal(5000 + BacklogRanks.Step, BacklogRanks.After(5000));
        }

        [Theory]
        [InlineData(1024L, 2048L)]
        [InlineData(0L, 2L)]
        [InlineData(-4096L, 4096L)]
        public void A_ticket_put_between_two_others_gets_a_rank_strictly_between_them(long above, long below)
        {
            var rank = BacklogRanks.Between(above, below);
            Assert.NotNull(rank);
            Assert.InRange(rank!.Value, above + 1, below - 1);
        }

        [Theory]
        [InlineData(10L, 11L)]
        [InlineData(10L, 10L)]
        public void Between_neighbours_with_no_room_there_is_no_rank(long above, long below) =>
            Assert.Null(BacklogRanks.Between(above, below));

        [Fact]
        public void The_first_and_the_last_place_are_outside_the_neighbour()
        {
            Assert.True(BacklogRanks.Between(null, 1024) < 1024);
            Assert.True(BacklogRanks.Between(1024, null) > 1024);
            Assert.NotNull(BacklogRanks.Between(null, null));
        }

        [Fact]
        public void After_renumbering_ten_placements_fit_between_two_neighbours()
        {
            long above = 0, below = BacklogRanks.Step;
            var placed = 0;
            while (BacklogRanks.Between(above, below) is long rank)
            {
                Assert.InRange(rank, above + 1, below - 1);
                below = rank; // always put the next one right above the last one placed
                placed++;
            }
            Assert.True(placed >= 10, $"only {placed} placements fit between two renumbered neighbours");
        }

        [Fact]
        public void Ranked_tickets_come_first_by_rank_then_the_unranked_by_number()
        {
            var tickets = new (int Number, long? Rank)[] { (1, null), (2, 3000), (3, 1000), (4, null), (5, 2000) };
            var order = BacklogRanks.InOrder(tickets, t => t.Rank, t => t.Number).Select(t => t.Number).ToList();
            Assert.Equal([3, 5, 2, 1, 4], order);
        }
    }
}
