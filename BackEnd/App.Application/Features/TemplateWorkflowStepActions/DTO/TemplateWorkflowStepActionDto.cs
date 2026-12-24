namespace App.Application.Features.TemplateWorkflowStepActions.Dto
{
    public record TemplateWorkflowStepActionDto{

        public Guid Id { get; set; }
        public Guid TemplateWorkflowStepId { get; set; }
        public string ActionName { get; set; }
        public int SortOrder { get; set; }
        public DateTime CreatedAt { get; set; }
}
}