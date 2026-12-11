using App.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Persistence.Repositories.TemplateWorkflowTransitionss
{
    public class TemplateWorkflowTransitionConfiguration : IEntityTypeConfiguration<TemplateWorkflowTransition>
    {
        public void Configure(EntityTypeBuilder<TemplateWorkflowTransition> builder)
        {
        }
    }
}
