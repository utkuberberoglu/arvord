using App.Application;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace CleanApp.API.ExceptionHandlers
{
    public class GlobalExceptionHandler : IExceptionHandler
    {
        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            // A request the server would not read (too large, broken off) says so itself; everything else is ours.
            var status = exception is BadHttpRequestException refused ? (HttpStatusCode)refused.StatusCode : HttpStatusCode.InternalServerError;
            var errorAsDto = ServiceResult.Fail(exception.Message, status);
            httpContext.Response.StatusCode=(int)status;
            httpContext.Response.ContentType = "application/json";
            await httpContext.Response.WriteAsJsonAsync(errorAsDto,cancellationToken:cancellationToken);
            return true;
        }
    }
}
