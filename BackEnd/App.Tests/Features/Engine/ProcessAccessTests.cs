using App.Application.Features.Assignments;
using App.Application.Features.Pages;
using App.Testing;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// Who may see what of a process (BackEnd/CLAUDE.md "Permission model" - who starts, "Request read rule"): the start
    /// page, its preview included, is for who may start the process; who can act on a step is shown to who may read its
    /// process - participants, their managers, administrators - and to nobody else.
    /// </summary>
    public sealed class ProcessAccessTests
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task Only_who_may_start_a_process_gets_a_preview_of_its_start_page(string engine)
        {
            var host = await Hosts.For(engine);
            var starter = await host.NewPersonAsync(null, "Starter");
            var outsider = await host.NewPersonAsync(null, "Outsider");
            var process = await (await ProcessDesign.CreateAsync(await host.Admin(), "Narrow")).AddActionAsync("Start", "Send");
            await process.AssignAsync("Start", Who.Person(starter.Id));
            await process.GoLiveAsync();
            var preview = new PagePreviewRequest(new Dictionary<Guid, object?>());

            (await starter.Api.Post<JsonElement>($"api/Processes/{process.Id}/Preview", preview)).Ok();
            (await outsider.Api.Post<JsonElement>($"api/Processes/{process.Id}/Preview", preview)).Refused(HttpStatusCode.Forbidden);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Who_can_act_on_a_step_is_shown_only_to_who_may_read_its_process(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Claims");
            var reviewer = await host.NewPersonAsync(null, "Reviewer");
            var outsider = await host.NewPersonAsync(null, "Outsider");
            var process = await (await (await (await ProcessDesign.CreateAsync(await host.Admin(), "Claim"))
                .AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Person(reviewer.Id)))
                .AddActionAsync("Review", "Approve");
            await process.GoLiveAsync();
            var started = await team.Member.StartAsync(process, "Send");
            var step = (await reviewer.TaskAsync(started.InstanceId, "Review")).StepId;

            var shown = (await reviewer.Api.Get<StepDelegationsDto>($"api/StepDelegations/{step}")).Ok(); // who can act
            Assert.Contains(shown.People, p => p.UserId == reviewer.Id);
            (await team.Member.Api.Get<StepDelegationsDto>($"api/StepDelegations/{step}")).Ok();       // the initiator
            (await team.Manager.Api.Get<StepDelegationsDto>($"api/StepDelegations/{step}")).Ok();      // above the initiator
            (await (await host.Admin()).Api.Get<StepDelegationsDto>($"api/StepDelegations/{step}")).Ok(); // an administrator
            (await outsider.Api.Get<StepDelegationsDto>($"api/StepDelegations/{step}")).Refused(HttpStatusCode.Forbidden);
        }
    }
}
