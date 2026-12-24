namespace App.Application.Features.TemplateWorkflowTransitions.Dto
{
    public record TemplateWorkflowTransitionDto{

        public Guid Id { get; set; }
        public Guid FromStepId { get; set; }
        public Guid ToStepId { get; set; }
        public DateTime CreatedAt { get; set; }
        public Guid TemplateWorkflowStepActionId { get; set; }
}
}