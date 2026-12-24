namespace App.Application.Features.TemplateWorkflowSteps.Dto
{
    public record TemplateWorkflowStepDto{

        public Guid Id { get; set; }
        public Guid TemplateWorkflowId { get; set; }
        public string Name { get; set; }
        public string StepType { get; set; }
        public int SortOrder { get; set; }
        public DateTime CreatedAt { get; set; }
}
}