using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace App.Domain.Entities
{
    /// <summary>A part of what a project builds (2026-11-06, the work tracking plan's P3): its tickets are sorted by it; Lead: who looks after it.</summary>
    public class ProjectComponent
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Projectid { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public Guid? Leaduserid { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }

    /// <summary>A ticket's component.</summary>
    [PrimaryKey(nameof(Projectticketid), nameof(Projectcomponentid))]
    public class ProjectTicketComponent
    {
        public Guid Projectticketid { get; set; }
        public Guid Projectcomponentid { get; set; }
        public DateTime Createdat { get; set; }
    }

    /// <summary>A person's vote for a ticket (one each): how many want it is counted, never stored.</summary>
    [PrimaryKey(nameof(Projectticketid), nameof(Userid))]
    public class ProjectTicketVote
    {
        public Guid Projectticketid { get; set; }
        public Guid Userid { get; set; }
        public DateTime Createdat { get; set; }
    }

    /// <summary>A link from a ticket to a page anywhere (http or https), with the name it shows.</summary>
    public class ProjectTicketWebLink
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Projectticketid { get; set; }
        public string Url { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public Guid Actorid { get; set; }
        public DateTime Createdat { get; set; }
    }

    /// <summary>A person's reaction to a comment: one row per person per emoji (doing it again takes it back), as in the chat.</summary>
    [PrimaryKey(nameof(Projectticketcommentid), nameof(Userid), nameof(Emoji))]
    public class ProjectTicketCommentReaction
    {
        public Guid Projectticketcommentid { get; set; }
        public Guid Userid { get; set; }
        public string Emoji { get; set; } = string.Empty;
        public DateTime Createdat { get; set; }
    }
}
