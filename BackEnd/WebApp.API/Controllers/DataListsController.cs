using App.Application;
using App.Application.Features.DataLists;
using CleanApp.API.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// The processes' list pages (SDK 1.14 [DataList]): the rows at the top, or under one row (parent). Who may open a
    /// list is the service's rule (whoever may start its process, and administrators).
    /// </summary>
    public class DataListsController(IDataListService dataLists) : CustomBaseController
    {
        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(ServiceResult<DataListDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ServiceResult<DataListDto>), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ServiceResult<DataListDto>), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Get(Guid id, [FromQuery] string? filter, [FromQuery] string? q, [FromQuery] Guid? parent) =>
            CreateActionResult(await dataLists.GetAsync(id, filter, q, parent));

        /// <summary>The list (its top rows, as filtered) downloaded in the format asked for.</summary>
        [HttpGet("{id:guid}/Export")]
        public async Task<IActionResult> Export(Guid id, [FromQuery] string? format, [FromQuery] string? filter, [FromQuery] string? q,
            [FromServices] App.Application.Features.Reports.IReportExportService reports)
        {
            return CreateFileResult(await reports.ExportDataListAsync(id, format, filter, q));
        }
    }
}
