using App.Application.Texts;
using App.Domain.Enums;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// The one place for what a project turns on (2026-11-06, the work tracker at full parity): the backlog page, sprints
    /// planned in it, story points. A project with sprints works in Scrum (the board shows the running sprint), one without
    /// in Kanban (the board shows everything); nothing stores which - it is read from the features.
    /// </summary>
    public static class ProjectFeatureRules
    {
        public static readonly IReadOnlyList<ProjectFeatureKind> All = Enum.GetValues<ProjectFeatureKind>();

        /// <summary>What a project made before features existed has: everything, as it worked then.</summary>
        public static readonly IReadOnlyList<ProjectFeatureKind> Everything = All;

        public static bool IsScrum(IReadOnlyCollection<ProjectFeatureKind> features) => features.Contains(ProjectFeatureKind.Sprints);

        /// <summary>The features asked by their names; null when one is not a feature.</summary>
        public static List<ProjectFeatureKind>? Read(IEnumerable<string>? names)
        {
            var read = new List<ProjectFeatureKind>();
            foreach (var name in names ?? [])
            {
                if (!Enum.TryParse<ProjectFeatureKind>(name?.Trim(), ignoreCase: true, out var feature) || !Enum.IsDefined(feature))
                    return null;
                if (!read.Contains(feature))
                    read.Add(feature);
            }
            return read;
        }

        /// <summary>Why a project cannot have these features (null: it can). sprintRunning: one of its sprints is running now.</summary>
        public static string? Problem(IReadOnlyCollection<ProjectFeatureKind> wanted, bool sprintRunning) =>
            wanted.Contains(ProjectFeatureKind.Sprints) && !wanted.Contains(ProjectFeatureKind.Backlog)
                ? Text.Of("projects.sprintsNeedBacklog")
            : !wanted.Contains(ProjectFeatureKind.Sprints) && sprintRunning
                ? Text.Of("projects.sprintRunningCannotTurnOff")
            : null;

        /// <summary>What a screen says when a feature is off and something asks for it.</summary>
        public static string Off(ProjectFeatureKind feature) => feature switch
        {
            ProjectFeatureKind.Backlog => Text.Of("projects.backlogOff"),
            ProjectFeatureKind.Sprints => Text.Of("projects.sprintsOff"),
            _ => Text.Of("projects.estimationOff")
        };
    }

    /// <summary>The colours a project may take: the product's tones (tokens.css --org-tone-1..8), by name.</summary>
    public static class ProjectTones
    {
        public static readonly IReadOnlyList<string> All = ["blue", "amber", "violet", "green", "magenta", "teal", "indigo", "sky"];

        /// <summary>The tone asked (null or empty: none); false when it is not one of them.</summary>
        public static bool TryRead(string? asked, out string? tone)
        {
            tone = string.IsNullOrWhiteSpace(asked) ? null : asked.Trim().ToLowerInvariant();
            return tone is null || All.Contains(tone);
        }
    }
}
