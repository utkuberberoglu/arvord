using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace App.Domain.Entities
{
    /// <summary>
    /// A piece of development the company's code host told about (owner, 2026-12-10, README "To do" 6 G): a commit, a branch or a
    /// pull / merge request, in one repository. Kind (CodeItemKinds) and Ref name it there - a commit's id, a branch's name, a
    /// request's number -, one row each. Title: a commit's first line or a request's title (a branch has none: its name is its Ref).
    /// State and the branches: a request's only. At: when it was made on the host (a branch: when the host first told of it). A
    /// branch deleted on the host goes, with its links. The tickets it names are ProjectTicketCodeItems. Written only by the code
    /// host's hook (CodeHostService); runtime data, not in the audit log.
    /// </summary>
    public class CodeItem
    {
        [Key]
        public Guid Id { get; set; }
        public string Kind { get; set; } = CodeItemKinds.Commit;
        public string Repository { get; set; } = string.Empty;
        public string Ref { get; set; } = string.Empty;
        public string? Title { get; set; }
        public string Url { get; set; } = string.Empty;
        public string? Author { get; set; }
        public string? State { get; set; }
        public string? Sourcebranch { get; set; }
        public string? Targetbranch { get; set; }
        public DateTime At { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
    }

    /// <summary>A ticket a piece of development names by its key (in a commit's message, a branch's name, a request's title or branch).</summary>
    [PrimaryKey(nameof(Projectticketid), nameof(Codeitemid))]
    public class ProjectTicketCodeItem
    {
        public Guid Projectticketid { get; set; }
        public Guid Codeitemid { get; set; }
        public DateTime Createdat { get; set; }
    }

    /// <summary>What a CodeItem is (the column's check).</summary>
    public static class CodeItemKinds
    {
        public const string Commit = "Commit";
        public const string Branch = "Branch";
        public const string Request = "Request";
        public static readonly IReadOnlyList<string> All = [Commit, Branch, Request];
    }

    /// <summary>Where a pull / merge request is (the column's check): open, merged, or closed without merging.</summary>
    public static class CodeRequestStates
    {
        public const string Open = "Open";
        public const string Merged = "Merged";
        public const string Closed = "Closed";
        public static readonly IReadOnlyList<string> All = [Open, Merged, Closed];
    }

    /// <summary>The code hosts the company may choose (CompanySetting.Codehostkind; the column's check).</summary>
    public static class CodeHostKinds
    {
        public const string GitHub = "GitHub";
        public const string GitLab = "GitLab";
        public const string AzureDevOps = "AzureDevOps";
        public static readonly IReadOnlyList<string> All = [GitHub, GitLab, AzureDevOps];
    }
}
