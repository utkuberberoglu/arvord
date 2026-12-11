using App.Application;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CleanApp.API.Filters
{
    /// <summary>
    /// Lets a page's actions run only for a caller that may open the page: the permission AppPages gives it (the
    /// same catalog the menu reads, so a page in the menu opens and one not in it does not); otherwise 403 with
    /// the usual ServiceResult envelope. Hiding a menu item is not protection; this is.
    /// </summary>
    public class RequirePageAttribute : TypeFilterAttribute
    {
        public RequirePageAttribute(string page) : base(typeof(PermissionFilter))
        {
            Arguments = [AppPages.PermissionOf(page)
                ?? throw new ArgumentException($"The page \"{page}\" is everyone's: it needs no guard.", nameof(page))];
        }
    }

    public class PermissionFilter(
        string code,
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IPermissionResolver permissionResolver) : IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var user = currentUser.UserId is Guid id ? await userRepository.GetByIdAsync(id) : null;
            if (user is null || !(await permissionResolver.LoadAsync()).Has(user, code))
            {
                context.Result = new ObjectResult(ServiceResult<object>.Fail(App.Application.Texts.Text.Of("common.notAllowed")))
                {
                    StatusCode = StatusCodes.Status403Forbidden
                };
                return;
            }
            await next();
        }
    }
}
