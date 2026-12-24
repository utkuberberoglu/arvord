using App.Application.Features.Designer;
using App.Application.Features.InstanceFlow.Dto;
using App.Testing;
using System.Net;

namespace App.Tests.Features.Calendar
{
    /// <summary>
    /// The business calendar's choices in the designer (BackEnd/CLAUDE.md "Business calendar" → Timers, Scheduled starts): a
    /// step's timer counts the clock unless it is set to working time, and keeps its choice until the timer is removed; a
    /// scheduled start runs on a day off unless it is set to move to the next working day or to skip; anything else is
    /// refused.
    /// </summary>
    public sealed class CalendarChoicesTests
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task A_timer_counts_the_clock_unless_it_is_set_to_working_time(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var approver = await host.NewPersonAsync(null);
            var process = await (await ProcessDesign.CreateAsync(admin, "Timers " + ApiHost.Unique())).AddActionAsync("Start", "Send");
            await process.AddPathToNewStepAsync("Start", "Send", "Approve", Who.Person(approver.Id));
            await process.AddActionAsync("Approve", "Approve");
            var step = process.Step("Approve");
            var action = process.Action("Approve", "Approve").ActionId;
            var assignees = new List<App.Application.Features.Assignments.AssigneeRequest> { Who.Person(approver.Id) };
            var path = $"api/Design/Steps/{step.TemplateStepId}";

            var clock = (await admin.Api.Put<DesignDto>(path, new SaveStepRequest("Approve", assignees, 480, action))).Ok();
            Assert.Equal("Clock", clock.Nodes.Single(n => n.Name == "Approve").TimerCounts);

            var working = (await admin.Api.Put<DesignDto>(path, new SaveStepRequest("Approve", assignees, 480, action, null, "WorkingTime"))).Ok();
            Assert.Equal("WorkingTime", working.Nodes.Single(n => n.Name == "Approve").TimerCounts);

            // Saved without saying: it stays; removed with the timer.
            var kept = (await admin.Api.Put<DesignDto>(path, new SaveStepRequest("Approve", assignees, 240, action))).Ok();
            Assert.Equal("WorkingTime", kept.Nodes.Single(n => n.Name == "Approve").TimerCounts);
            var removed = (await admin.Api.Put<DesignDto>(path, new SaveStepRequest("Approve", assignees))).Ok();
            Assert.Null(removed.Nodes.Single(n => n.Name == "Approve").TimerCounts);

            Assert.NotEmpty((await admin.Api.Put<DesignDto>(path, new SaveStepRequest("Approve", assignees, 480, action, null, "Lunar"))).Refused(HttpStatusCode.BadRequest));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_scheduled_start_runs_on_a_day_off_unless_it_is_set_otherwise(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var process = await (await ProcessDesign.CreateAsync(admin, "Schedules " + ApiHost.Unique())).AddActionAsync("Start", "Send");
            await process.AssignAsync("Start", Who.Person(admin.Id));
            var path = $"api/Design/Steps/{process.Start.TemplateStepId}/Schedules";
            var tomorrow = DateTime.UtcNow.AddDays(1);

            var first = (await admin.Api.Post<DesignDto>(path, new AddScheduleRequest("Daily", tomorrow, admin.Id, null))).Ok();
            var second = (await admin.Api.Post<DesignDto>(path, new AddScheduleRequest("Weekly", tomorrow, admin.Id, null, "NextWorkday"))).Ok();
            var schedules = second.Nodes.Single(n => n.StepType == "Start").Schedules;
            Assert.Equal(2, schedules.Count);
            Assert.Contains(schedules, s => s.Repeat == "Daily" && s.OnNonWorkingDay == "Run");
            Assert.Contains(schedules, s => s.Repeat == "Weekly" && s.OnNonWorkingDay == "NextWorkday");
            Assert.All(schedules, s => Assert.NotNull(s.NextRunAt));

            Assert.NotEmpty((await admin.Api.Post<DesignDto>(path, new AddScheduleRequest("Daily", tomorrow, admin.Id, null, "Sometimes"))).Refused(HttpStatusCode.BadRequest));
            Assert.Single(first.Nodes.Single(n => n.StepType == "Start").Schedules);
        }
    }
}
