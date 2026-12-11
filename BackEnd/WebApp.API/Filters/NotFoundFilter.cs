using App.Application.Contracts.Persistence;
using App.Repositories;
using Microsoft.AspNetCore.Mvc.Filters;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CleanApp.API.Filters
{
    public class NotFoundFilter<T>(IGenericRepository<T> genericRepository) :Attribute, IAsyncActionFilter where T : class
    {

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {


        }
    }
}
