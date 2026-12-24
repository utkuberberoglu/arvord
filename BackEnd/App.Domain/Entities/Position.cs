using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace App.Domain.Entities
{

    public class Position
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; }
        public Guid? Departmentid { get; set; }
        public Guid? Managerpositionid { get; set; }

        /// <summary>Derived, never stored: a position is in the chart when it has a department.</summary>
        [NotMapped]
        public bool InChart => Departmentid != null;
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        public DateTime? Updatedat { get; set; }
        public virtual Department? Department { get; set; }
        public virtual ICollection<Position> InverseManagerPositionNavigation { get; set; } = new List<Position>();
        public virtual Position? ManagerPositionIdNavigation { get; set; }
        public virtual ICollection<User> Users { get; set; } = new List<User>();
    }
}
