using App.Application;
using App.Application.Features.Access;
using App.Application.Features.Calendar;
using CleanApp.API.Controllers;
using CleanApp.API.Filters;
using Microsoft.AspNetCore.Mvc;

namespace App.API.Controllers
{
    /// <summary>
    /// Administration → Business calendar (administrators; user decisions 2026-11-15): the company's one calendar - its time
    /// zone and working week (saved whole), its holidays - shown a year at a time (?year=, this year by default; every
    /// change answers the whole page for that year), and "Try it": when a length of working time from a moment ends.
    /// </summary>
    [ProducesResponseType(typeof(ServiceResult<BusinessCalendarDto>), StatusCodes.Status200OK)]
    [RequirePage(AppPages.BusinessCalendar)]
    public class BusinessCalendarController(IBusinessCalendarService calendar) : CustomBaseController
    {
        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] int? year) => CreateActionResult(await calendar.GetAsync(year));

        [HttpPut("Week")]
        public async Task<IActionResult> SaveWeek(SaveWeekRequest request, [FromQuery] int? year) =>
            CreateActionResult(await calendar.SaveWeekAsync(request, year));

        [HttpPost("Holidays")]
        public async Task<IActionResult> AddHoliday(SaveHolidayRequest request, [FromQuery] int? year) =>
            CreateActionResult(await calendar.AddHolidayAsync(request, year));

        [HttpPut("Holidays/{id:guid}")]
        public async Task<IActionResult> UpdateHoliday(Guid id, SaveHolidayRequest request, [FromQuery] int? year) =>
            CreateActionResult(await calendar.UpdateHolidayAsync(id, request, year));

        [HttpDelete("Holidays/{id:guid}")]
        public async Task<IActionResult> DeleteHoliday(Guid id, [FromQuery] int? year) =>
            CreateActionResult(await calendar.DeleteHolidayAsync(id, year));

        /// <summary>When a length of working time (minutes) from a moment on the calendar's own clock (at=2026-11-20T16:00; now by default) ends.</summary>
        [HttpGet("Try")]
        [ProducesResponseType(typeof(ServiceResult<WorkingTimeTryDto>), StatusCodes.Status200OK)]
        public async Task<IActionResult> Try([FromQuery] int minutes, [FromQuery] string? at) =>
            CreateActionResult(await calendar.TryAsync(at, minutes));
    }
}
