using App.Application;
using App.Application.Features.Search;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>The search screen's one call: a request number, or words in the values of submitted steps.</summary>
    public class SearchController(ISearchService searchService) : CustomBaseController
    {
        [HttpGet]
        [ProducesResponseType(typeof(ServiceResult<SearchResultDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ServiceResult<SearchResultDto>), StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> Get([FromQuery] string? q, [FromQuery] Guid? process, [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int page = 0) =>
            CreateActionResult(await searchService.SearchAsync(new SearchRequest(q, process, from, to, page)));
    }
}
