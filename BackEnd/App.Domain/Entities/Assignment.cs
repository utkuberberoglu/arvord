using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A "who" list (user decision 2026-10-07): its assignees, resolved to people when asked. Whatever needs such a list
    /// holds one Id: a step who does it (on the start: who may start the process) and who watches it; later permissions
    /// and delegations. A list belongs to the one place that holds it; deleting it deletes its assignees.
    /// </summary>
    public class Assignment
    {
        [Key]
        public Guid Id { get; set; }
        public DateTime Createdat { get; set; }
        public virtual ICollection<Assignee> Assignees { get; set; } = new List<Assignee>();
    }
}
