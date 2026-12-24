using App.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Persistence.Repositories.TemplateWorkflowStepActionss
{
    public class TemplateWorkflowStepActionConfiguration : IEntityTypeConfiguration<TemplateWorkflowStepAction>
    {
        public void Configure(EntityTypeBuilder<TemplateWorkflowStepAction> builder)
        {
        }
    }
}
