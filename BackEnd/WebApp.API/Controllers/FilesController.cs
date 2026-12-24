using App.Application;
using App.Application.Features.Access;
using App.Application.Features.Files;
using CleanApp.API.Filters;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace App.API.Controllers
{
    /// <summary>
    /// Files: a person uploads one (the answer is its Id and a link; the Id goes into a form or a message), and a file is
    /// read only with a link a screen gave (no Id-based reading). An image is shown in the page; any other file is sent
    /// as a download. The rules are the service's.
    /// </summary>
    public class FilesController(IFilesService files, IFileCheck check) : CustomBaseController
    {
        /// <summary>
        /// Administration → Files: every file's content is in the store and unchanged (administrators; it reads every file,
        /// so it can take a while; leaving the page stops it).
        /// </summary>
        [HttpPost("Check")]
        [RequirePage(AppPages.Files)]
        [ProducesResponseType(typeof(ServiceResult<FileCheckDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Check() => CreateActionResult(await check.CheckAsync(HttpContext.RequestAborted));

        /// <summary>attachment=true: any file but programs and scripts (a message's attachment); otherwise an image.</summary>
        [HttpPost]
        [RequestSizeLimit(long.MaxValue)] // the customer's limit (Files:MaxBytes) is checked while reading
        [ProducesResponseType(typeof(ServiceResult<UploadedFileDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Upload(IFormFile file, [FromQuery] bool attachment = false)
        {
            await using var content = file.OpenReadStream();
            return CreateActionResult(await files.UploadAsync(file.FileName, content, attachment));
        }

        [HttpGet("content/{token}")]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous] // the link is the right to read (an <img> sends no access token)
        public async Task<IActionResult> Content(string token)
        {
            var result = await files.OpenAsync(token);
            if (result.IsFail || result.Data is not { } found)
                return NotFound();
            // Kept by this browser only, as long as the link may be used; the same content has the same tag.
            Response.Headers[HeaderNames.CacheControl] = "private, max-age=3600";
            Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
            var tag = new EntityTagHeaderValue($"\"{found.ETag}\"");
            // Not an image: a download under its own name (a browser never opens it as a page of this site).
            return found.Inline
                ? File(found.Content, found.ContentType, entityTag: tag, lastModified: null)
                : File(found.Content, found.ContentType, found.Name, lastModified: null, entityTag: tag);
        }

        /// <summary>A person's picture (user decision 2026-10-29): served while it is someone's picture; its link never changes.</summary>
        [HttpGet("photo/{token}")]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous] // the link is the right to read (an <img> sends no access token)
        public async Task<IActionResult> Photo(string token)
        {
            var result = await files.OpenPhotoAsync(token);
            if (result.IsFail || result.Data is not { } found)
                return NotFound();
            // A new picture is a new link: this one may be kept for good.
            Response.Headers[HeaderNames.CacheControl] = "private, max-age=31536000, immutable";
            Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
            return File(found.Content, found.ContentType, entityTag: new EntityTagHeaderValue($"\"{found.ETag}\""), lastModified: null);
        }
    }
}
