using App.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Persistence.Repositories.TemplateWorkflowss
{
    public class TemplateWorkflowConfiguration : IEntityTypeConfiguration<TemplateWorkflow>
    {
        public void Configure(EntityTypeBuilder<TemplateWorkflow> builder)
        {
        }
    }
}
