using App.Application.Contracts.Persistence;
using App.Application.Texts;
using App.Domain.Entities;

namespace App.Application.Features.Projects
{
    /// <summary>
    /// The one place that says which setup a project uses (2026-11-06, the two project kinds): a shared-setup project points
    /// to a company setup (Projects.TicketSetupId; the administration changes it), an independent project points to none and
    /// uses its own (TicketSetups.ProjectId; its administrators change it). The kind is never stored: it is whether the
    /// project points to one. Every reader of a project's types, workflows and fields asks here.
    /// </summary>
    public interface IProjectSetup
    {
        /// <summary>The setup the project uses (Guid.Empty when the project is not found).</summary>
        Guid SetupIdOf(Guid projectId);

        Guid SetupIdOf(Project project);

        /// <summary>The projects that use the setup (a company setup: those that point to it; a project's own: that project).</summary>
        List<Guid> ProjectsOf(Guid setupId);
    }

    public static class ProjectKinds
    {
        /// <summary>An independent project uses its own setup (team-managed in the market's words: its administrators set it up).</summary>
        public static bool IsIndependent(Project project) => project.Ticketsetupid is null;

        /// <summary>What a screen says when a shared setup's part is asked to change in a project.</summary>
        public static string Shared => Text.Of("projects.sharedSetup");
    }

    public sealed class ProjectSetup(
        IGenericRepository<Project> projectRepository,
        IGenericRepository<TicketSetup> setupRepository) : IProjectSetup
    {
        public Guid SetupIdOf(Guid projectId) =>
            projectRepository.Where(p => p.Id == projectId).Select(p => p.Ticketsetupid).FirstOrDefault()
            ?? OwnSetupOf(projectId);

        public Guid SetupIdOf(Project project) => project.Ticketsetupid ?? OwnSetupOf(project.Id);

        public List<Guid> ProjectsOf(Guid setupId)
        {
            var owner = setupRepository.Where(s => s.Id == setupId).Select(s => s.Projectid).FirstOrDefault();
            return owner is Guid own
                ? [own]
                : projectRepository.Where(p => p.Ticketsetupid == setupId).Select(p => p.Id).ToList();
        }

        private Guid OwnSetupOf(Guid projectId) =>
            setupRepository.Where(s => s.Projectid == projectId).Select(s => (Guid?)s.Id).FirstOrDefault() ?? Guid.Empty;
    }
}
