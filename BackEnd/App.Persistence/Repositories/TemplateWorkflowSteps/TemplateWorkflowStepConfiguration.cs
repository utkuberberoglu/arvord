using App.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Persistence.Repositories.TemplateWorkflowStepss
{
    public class TemplateWorkflowStepConfiguration : IEntityTypeConfiguration<TemplateWorkflowStep>
    {
        public void Configure(EntityTypeBuilder<TemplateWorkflowStep> builder)
        {
        }
    }
}
