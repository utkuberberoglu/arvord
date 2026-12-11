using App.Application.Features.Engine;
using App.Application.Features.Tasks;
using App.Testing;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// A "Date &amp; time" field on a real process (user request 2026-11-28: hourly leave; BackEnd/CLAUDE.md, FormValues): a
    /// moment sent from a page in the person's own clock is kept and given back as the same moment in UTC, on both databases;
    /// text that is not a moment stops the start with the field's name.
    /// </summary>
    public sealed class DateTimeFieldTests
    {
        private static async Task<(ProcessDesign Design, Guid Starts)> HourlyLeaveAsync(ApiHost host)
        {
            var admin = await host.Admin();
            var design = await (await ProcessDesign.CreateAsync(admin, "Hourly leave " + Guid.NewGuid().ToString("N")[..6])).AddActionAsync("Start", "Send");
            await design.AddPathToNewStepAsync("Start", "Send", "Check", Who.Initiator);
            await design.AddActionAsync("Check", "Done");
            var starts = Guid.NewGuid();
            await design.AddFieldWithIdAsync(host, starts, "Starts", "Starts", FieldDataTypes.DateTime);
            await design.GoLiveAsync();
            return (design, starts);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_date_and_time_comes_back_as_the_same_moment(string engine)
        {
            var host = await Hosts.For(engine);
            var (design, starts) = await HourlyLeaveAsync(host);
            var initiator = await host.NewPersonAsync(null);

            var started = await initiator.StartAsync(design, "Send", new() { [starts] = "2026-11-28T09:30:00+03:00" });

            var page = (await initiator.Api.Get<TaskDto>($"api/Tasks/Process?id={started.InstanceId}")).Ok();
            var field = page.Fields.Single(f => f.FieldId == starts);
            Assert.Equal(FieldDataTypes.DateTime, field.DataType);
            Assert.Equal("2026-11-28T06:30:00Z", ((JsonElement)field.Value!).GetString());
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Text_that_is_not_a_moment_stops_the_start_with_the_fields_name(string engine)
        {
            var host = await Hosts.For(engine);
            var (design, starts) = await HourlyLeaveAsync(host);
            var initiator = await host.NewPersonAsync(null);

            var refused = (await initiator.TryStartAsync(design, "Send", new() { [starts] = "tomorrow" })).Refused(HttpStatusCode.BadRequest);

            Assert.Contains("\"Starts\" must be a date and a time.", refused);
        }
    }
}
