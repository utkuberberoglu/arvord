using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{

    /// <summary>
    /// A field of a process form. Process code is tied to it by Id ([Field("...")]) and form values are
    /// stored by Id, so Code and Label may change. DataType never changes once used.
    /// </summary>
    public class TemplateWorkflowField
    {
        /// <summary>The longest Code (the C# property name made from the label): its column's length, the one place for it.</summary>
        public const int CodeMaxLength = 100;
        /// <summary>The longest Label: its column's length, the one place for it.</summary>
        public const int LabelMaxLength = 200;

        [Key]
        public Guid Id { get; set; }
        public Guid Templateworkflowid { get; set; }
        public string Code { get; set; }
        public string Label { get; set; }
        public string Datatype { get; set; }
        public int Sortorder { get; set; }
        public bool Isdeleted { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        /// <summary>A table's column: the Table field it belongs to (null: a field of the form itself).</summary>
        public Guid? Parentfieldid { get; set; }
        public virtual TemplateWorkflow? TemplateWorkflow { get; set; }
        public virtual ICollection<TemplateWorkflowStepField> TemplateWorkflowStepFields { get; set; } = new List<TemplateWorkflowStepField>();
    }
}
