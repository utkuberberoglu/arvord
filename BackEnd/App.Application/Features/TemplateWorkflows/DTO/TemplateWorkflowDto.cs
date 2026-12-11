namespace App.Application.Features.TemplateWorkflows.Dto
{
    public record TemplateWorkflowDto{

        public Guid Id { get; set; }
        public string Name { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
}
}