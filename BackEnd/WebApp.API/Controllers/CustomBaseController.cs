using App.Application;
using App.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace CleanApp.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CustomBaseController : ControllerBase
    {
        [NonAction]
        public IActionResult CreateActionResult<T>(ServiceResult<T> result)
        {
            if (result.Status == HttpStatusCode.NoContent)
            {
                return NoContent();
            }
            if (result.Status == HttpStatusCode.Created)
            {
                return Created(result.UrlAsCreated, result);
            }
            return new ObjectResult(result) { StatusCode = result.Status.GetHashCode() };
        }
        [NonAction]
        public IActionResult CreateActionResult(ServiceResult result)
        {
            if (result.Status == HttpStatusCode.NoContent)
            {
                return new ObjectResult(null) { StatusCode = result.Status.GetHashCode() };
            }
            return new ObjectResult(result) { StatusCode = result.Status.GetHashCode() };

        }

        /// <summary>A report's file, written straight into the download (never whole in memory); a refusal as usual.</summary>
        [NonAction]
        public IActionResult CreateFileResult(ServiceResult<App.Application.Features.Reports.ReportFile> result) =>
            result.IsFail ? CreateActionResult(result) : new ReportFileResult(result.Data!);

        private sealed class ReportFileResult(App.Application.Features.Reports.ReportFile file) : IActionResult
        {
            public async Task ExecuteResultAsync(ActionContext context)
            {
                var response = context.HttpContext.Response;
                response.ContentType = file.ContentType;
                var disposition = new Microsoft.Net.Http.Headers.ContentDispositionHeaderValue("attachment");
                disposition.SetHttpFileName(file.FileName); // as File(...) names it: filename and filename*
                response.Headers.ContentDisposition = disposition.ToString();
                await file.WriteToAsync(response.Body);
            }
        }
    }
}
