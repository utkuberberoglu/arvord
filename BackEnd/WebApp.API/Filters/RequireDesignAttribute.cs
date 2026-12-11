using App.Application;
using App.Application.Features.Access;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CleanApp.API.Filters
{
    /// <summary>
    /// Lets a design action run only for a caller who may design what it is about (workflow.design per process):
    /// the target says what the route's Id is (a process, a step, an action, a path, a field), IDesignAccess finds
    /// the process. Any: the Design list; General: creating a process. Otherwise 403 with the usual envelope.
    /// </summary>
    public class RequireDesignAttribute : TypeFilterAttribute
    {
        public RequireDesignAttribute(DesignTarget target, string routeId = "id") : base(typeof(DesignFilter))
        {
            Arguments = [target, routeId];
        }
    }

    public class DesignFilter(DesignTarget target, string routeId, IDesignAccess access) : IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            Guid? id = context.RouteData.Values.TryGetValue(routeId, out var value) && Guid.TryParse(value?.ToString(), out var parsed) ? parsed : null;
            if (!await access.CanDesignAsync(target, id))
            {
                context.Result = new ObjectResult(ServiceResult<object>.Fail(DesignAccess.NotAllowed))
                {
                    StatusCode = StatusCodes.Status403Forbidden
                };
                return;
            }
            await next();
        }
    }
}
