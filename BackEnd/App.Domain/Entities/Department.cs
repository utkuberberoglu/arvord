using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace App.Domain.Entities
{

    public class Department
    {
        [Key]
        public Guid Id { get; set; }
        public string Name { get; set; }
        public Guid? Parentdepartmentid { get; set; }
        public Guid? Manageruserid { get; set; }
        public bool Isroot { get; set; }

        /// <summary>Derived, never stored: the root, or hangs under a department (which is then in the chart too).</summary>
        [NotMapped]
        public bool InChart => Isroot || Parentdepartmentid != null;
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        public DateTime? Updatedat { get; set; }
        public virtual User? User { get; set; }
        public virtual ICollection<Department> InverseParentDepartmentNavigation { get; set; } = new List<Department>();
        public virtual Department? ParentDepartmentIdNavigation { get; set; }
        public virtual ICollection<Position> Positions { get; set; } = new List<Position>();
    }
}
