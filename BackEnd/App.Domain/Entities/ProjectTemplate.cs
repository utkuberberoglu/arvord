using App.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// What a new project starts from (2026-11-06; Scrum, Kanban, Bug tracking, Task tracking and Project management are the
    /// rows the product starts with - data the administration changes): its ticket types, the company workflow its types get
    /// a copy of, and the features it turns on. A project does not keep which template it came from: after creation it is
    /// its own.
    /// </summary>
    public class ProjectTemplate
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public ProjectTemplateFamily Family { get; set; }
        /// <summary>The company workflow (a template: TicketWorkflows.ProjectId NULL) a new project's types get a copy of.</summary>
        public Guid Ticketworkflowid { get; set; }
        public int Sortorder { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual ICollection<ProjectTemplateType> Types { get; set; } = new List<ProjectTemplateType>();
        public virtual ICollection<ProjectTemplateFeature> Features { get; set; } = new List<ProjectTemplateFeature>();
    }

    /// <summary>A ticket type a template gives its projects.</summary>
    [PrimaryKey(nameof(Projecttemplateid), nameof(Tickettypeid))]
    public class ProjectTemplateType
    {
        public Guid Projecttemplateid { get; set; }
        public Guid Tickettypeid { get; set; }
        public DateTime Createdat { get; set; }
    }

    /// <summary>A feature a template turns on in its projects.</summary>
    [PrimaryKey(nameof(Projecttemplateid), nameof(Feature))]
    public class ProjectTemplateFeature
    {
        public Guid Projecttemplateid { get; set; }
        public ProjectFeatureKind Feature { get; set; }
        public DateTime Createdat { get; set; }
    }

    /// <summary>A feature a project has turned on (a row: on; no row: off). Which go together: ProjectFeatureRules.</summary>
    [PrimaryKey(nameof(Projectid), nameof(Feature))]
    public class ProjectFeature
    {
        public Guid Projectid { get; set; }
        public ProjectFeatureKind Feature { get; set; }
        public DateTime Createdat { get; set; }
    }

    /// <summary>A group of projects in the company's own words (Product, Internal, Customers...): the projects list filters by it.</summary>
    public class ProjectCategory
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }
}
