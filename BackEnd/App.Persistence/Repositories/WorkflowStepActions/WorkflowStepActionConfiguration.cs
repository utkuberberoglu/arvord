using App.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Persistence.Repositories.WorkflowStepActionss
{
    public class WorkflowStepActionConfiguration : IEntityTypeConfiguration<WorkflowStepAction>
    {
        public void Configure(EntityTypeBuilder<WorkflowStepAction> builder)
        {
        }
    }
}
