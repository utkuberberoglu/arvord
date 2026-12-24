using App.Domain.Enums;
using System.ComponentModel.DataAnnotations;
namespace App.Domain.Entities
{
    /// <summary>
    /// A scheduled start (user decision 2026-10-07): the process starts by itself at set times, on someone's behalf,
    /// taking a start action. It is an actor (same Id as its Actors row): the start actions it takes point to it, and
    /// when it last ran is read from them, never stored. Problem: why it could not start; set, it waits until tried again.
    /// </summary>
    public class TemplateWorkflowSchedule
    {
        [Key]
        public Guid Id { get; set; }
        public Guid Templateworkflowstepactionid { get; set; }
        public Guid Onbehalfofuserid { get; set; }
        public ScheduleRepeat Repeat { get; set; }
        public DateTime Startsat { get; set; }
        /// <summary>A run on a day that is not a working day in the business calendar (2026-11-15): at its time anyway (default), on the next working day, or not at all.</summary>
        public OnNonWorkingDay Onnonworkingday { get; set; } = OnNonWorkingDay.Run;
        public string? Problem { get; set; }
        public DateTime Createdat { get; set; }
        /// <summary>When the row was last changed (null: never). Kept when it is saved (TimestampInterceptor); services do not set it.</summary>
        public DateTime? Updatedat { get; set; }
        public virtual Actor? Actor { get; set; }
        public virtual TemplateWorkflowStepAction? TemplateWorkflowStepAction { get; set; }
        public virtual User? OnBehalfOf { get; set; }
    }
}
