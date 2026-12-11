using App.Application.Texts;
using App.Domain.Entities;
using System.Globalization;

namespace App.Application.Features.Projects
{
    /// <summary>A sprint's state, read from its dates (never stored).</summary>
    public enum SprintState
    {
        /// <summary>Not started yet.</summary>
        Future,
        /// <summary>Started, not completed: the project's running sprint (one at most).</summary>
        Active,
        Closed
    }

    /// <summary>
    /// The one place for a sprint's rules (work tracking): the state its dates mean, what it may be called, and when
    /// it may be started. A sprint holds standard tickets; a sub-task is in its parent's sprint and an epic in none
    /// (TicketBook checks that when a ticket is put in one).
    /// </summary>
    public static class SprintRules
    {
        public static SprintState StateOf(ProjectSprint sprint) =>
            sprint.Completedat is not null ? SprintState.Closed
            : sprint.Startedat is not null ? SprintState.Active
            : SprintState.Future;

        /// <summary>Sprints in the order they are shown: the running one, then the ones not started as they were made, closed ones last.</summary>
        public static IEnumerable<ProjectSprint> InOrder(IEnumerable<ProjectSprint> sprints) =>
            sprints.OrderBy(s => StateOf(s) switch { SprintState.Active => 0, SprintState.Future => 1, _ => 2 })
                .ThenBy(s => s.Createdat).ThenBy(s => s.Name);

        /// <summary>The name a new sprint gets until someone names it: "Sprint N", the project's next by count (the first one free).</summary>
        public static string NextName(IReadOnlyCollection<string> names)
        {
            var taken = names.ToHashSet(StringComparer.OrdinalIgnoreCase);
            for (var number = names.Count + 1; ; number++)
            {
                var name = $"Sprint {number.ToString(CultureInfo.InvariantCulture)}";
                if (!taken.Contains(name))
                    return name;
            }
        }

        public static string? NameProblem(string name) =>
            name.Length == 0 ? Text.Of("projects.nameSprint")
            : name.Length > 200 ? Text.Of("projects.sprintNameTooLong")
            : null;

        public static string? GoalProblem(string? goal) =>
            goal is { Length: > 500 } ? Text.Of("projects.sprintGoalTooLong") : null;

        /// <summary>Reads a day (yyyy-MM-dd); empty: no day. False: not a day.</summary>
        public static bool TryDay(string? value, out DateTime? day)
        {
            day = null;
            if (string.IsNullOrWhiteSpace(value))
                return true;
            if (!DateTime.TryParseExact(value.Trim(), TicketColumns.DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                return false;
            day = parsed;
            return true;
        }

        /// <summary>Why the sprint cannot be started; null: it can. A sprint starts once, alone in its project, with something in it.</summary>
        public static string? StartProblem(ProjectSprint sprint, bool anotherRuns, int tickets) =>
            StateOf(sprint) != SprintState.Future ? Text.Of("projects.sprintStarted")
            : anotherRuns ? Text.Of("projects.otherSprintRuns")
            : tickets == 0 ? Text.Of("projects.sprintEmpty")
            : null;

        /// <summary>Why the day cannot be the end of a sprint that starts (or started) at the given time; null: it can.</summary>
        public static string? EndProblem(DateTime? endDay, DateTime start) =>
            endDay is null ? Text.Of("projects.sprintEndDay")
            : endDay.Value.Date <= start.Date ? Text.Of("projects.sprintEndsAfterStart")
            : null;
    }
}
