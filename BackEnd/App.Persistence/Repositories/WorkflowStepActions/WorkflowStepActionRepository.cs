using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Persistence.Repositories.WorkflowStepActions
{
    public class WorkflowStepActionRepository(AppDbContext context) : GenericRepository<WorkflowStepAction>(context), IWorkflowStepActionRepository
    {

    }
}
