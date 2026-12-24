using App.Application.Features.Projects;
using App.Domain.Entities;

namespace App.Tests.Rules
{
    /// <summary>
    /// A sprint (BackEnd/CLAUDE.md "Backlog and sprint"): its state comes from its dates (Future / Active / Closed); it starts
    /// once, when no other sprint of the project runs and it has at least one ticket; it ends after the day it starts; a new
    /// one is named "Sprint N"; shown running first, then the ones not started, closed ones last.
    /// </summary>
    public sealed class SprintRuleTests
    {
        private static readonly DateTime Now = new(2026, 11, 3, 9, 0, 0, DateTimeKind.Utc);

        private static ProjectSprint Sprint(string name, DateTime? started = null, DateTime? completed = null, int createdDaysAgo = 0) =>
            new() { Name = name, Startedat = started, Completedat = completed, Createdat = Now.AddDays(-createdDaysAgo) };

        [Fact]
        public void The_state_is_read_from_the_dates()
        {
            Assert.Equal(SprintState.Future, SprintRules.StateOf(Sprint("A")));
            Assert.Equal(SprintState.Active, SprintRules.StateOf(Sprint("B", started: Now)));
            Assert.Equal(SprintState.Closed, SprintRules.StateOf(Sprint("C", started: Now.AddDays(-14), completed: Now)));
        }

        [Fact]
        public void A_sprint_not_started_can_start_when_nothing_else_runs_and_it_holds_a_ticket() =>
            Assert.Null(SprintRules.StartProblem(Sprint("A"), anotherRuns: false, tickets: 1));

        [Fact]
        public void A_sprint_starts_only_once() =>
            Assert.NotNull(SprintRules.StartProblem(Sprint("A", started: Now), anotherRuns: false, tickets: 3));

        [Fact]
        public void A_closed_sprint_does_not_start_again() =>
            Assert.NotNull(SprintRules.StartProblem(Sprint("A", started: Now.AddDays(-14), completed: Now), anotherRuns: false, tickets: 3));

        [Fact]
        public void Only_one_sprint_of_a_project_runs_at_a_time() =>
            Assert.NotNull(SprintRules.StartProblem(Sprint("A"), anotherRuns: true, tickets: 3));

        [Fact]
        public void An_empty_sprint_does_not_start() =>
            Assert.NotNull(SprintRules.StartProblem(Sprint("A"), anotherRuns: false, tickets: 0));

        [Fact]
        public void A_sprint_ends_after_the_day_it_starts()
        {
            var start = new DateTime(2026, 11, 3, 15, 30, 0);
            Assert.NotNull(SprintRules.EndProblem(null, start));
            Assert.NotNull(SprintRules.EndProblem(new DateTime(2026, 11, 3), start));
            Assert.NotNull(SprintRules.EndProblem(new DateTime(2026, 11, 2), start));
            Assert.Null(SprintRules.EndProblem(new DateTime(2026, 11, 4), start));
        }

        [Theory]
        [InlineData(new string[0], "Sprint 1")]
        [InlineData(new[] { "Sprint 1", "Sprint 2" }, "Sprint 3")]
        [InlineData(new[] { "Release", "Sprint 2" }, "Sprint 3")]
        [InlineData(new[] { "Sprint 2" }, "Sprint 3")]
        [InlineData(new[] { "sprint 3", "Other" }, "Sprint 4")]
        public void A_new_sprint_is_named_sprint_n_with_the_first_free_number_from_the_count(string[] names, string expected) =>
            Assert.Equal(expected, SprintRules.NextName(names));

        [Fact]
        public void A_name_is_needed_and_has_a_limit()
        {
            Assert.NotNull(SprintRules.NameProblem(""));
            Assert.Null(SprintRules.NameProblem(new string('a', 200)));
            Assert.NotNull(SprintRules.NameProblem(new string('a', 201)));
            Assert.Null(SprintRules.GoalProblem(null));
            Assert.Null(SprintRules.GoalProblem(new string('g', 500)));
            Assert.NotNull(SprintRules.GoalProblem(new string('g', 501)));
        }

        [Fact]
        public void A_day_is_read_as_year_month_day_or_left_empty()
        {
            Assert.True(SprintRules.TryDay("2026-11-30", out var day));
            Assert.Equal(new DateTime(2026, 11, 30), day);
            Assert.True(SprintRules.TryDay("  ", out var none));
            Assert.Null(none);
            Assert.False(SprintRules.TryDay("30.11.2026", out _));
        }

        [Fact]
        public void Sprints_show_running_first_then_not_started_by_creation_then_closed()
        {
            var sprints = new[]
            {
                Sprint("Closed", started: Now.AddDays(-30), completed: Now.AddDays(-16), createdDaysAgo: 40),
                Sprint("Later", createdDaysAgo: 1),
                Sprint("Running", started: Now.AddDays(-2), createdDaysAgo: 20),
                Sprint("Sooner", createdDaysAgo: 5)
            };
            Assert.Equal(["Running", "Sooner", "Later", "Closed"], SprintRules.InOrder(sprints).Select(s => s.Name));
        }
    }
}
