using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Persistence.Repositories.TemplateWorkflowStepActions
{
    public class TemplateWorkflowStepActionRepository(AppDbContext context) : GenericRepository<TemplateWorkflowStepAction>(context), ITemplateWorkflowStepActionRepository
    {
        public Task<TemplateWorkflowStepAction?> GetTemplateWorkflowStepAsync(Guid? id)
        {
            return context.TemplateWorkflowStepActions
                .Include(x => x.TemplateWorkflowStep)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<TemplateWorkflowStepAction?>> GetTemplateWorkflowStepAsync()
        {
            return context.TemplateWorkflowStepActions
                .Include(x => x.TemplateWorkflowStep)
                .AsQueryable()
                .ToList();
        }
        public Task<TemplateWorkflowStepAction?> GetTemplateWorkflowTransitionsAsync(Guid? id)
        {
            return context.TemplateWorkflowStepActions
                .Include(x => x.TemplateWorkflowTransitions)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<TemplateWorkflowStepAction?>> GetTemplateWorkflowTransitionsAsync()
        {
            return context.TemplateWorkflowStepActions
                .Include(x => x.TemplateWorkflowTransitions)
                .AsQueryable()
                .ToList();
        }

    }
}
