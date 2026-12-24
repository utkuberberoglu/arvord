using App.Application.Features.Files;
using App.Application.Features.Notifications;
using App.Application.Features.Projects;
using App.Application.Features.Search;
using App.Testing;
using System.Net;
using System.Text.Json.Nodes;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// A ticket's rich text (2026-11-06, the work tracking plan's P2; BackEnd/CLAUDE.md "Ticket tracking"): what a document may not
    /// hold is refused and nothing of it is kept; a mention inside a table is a mention like any other (the person hears
    /// it); words in a table or a code block are found; an image is one of the ticket's own pictures; a plain text written
    /// before is read as it was.
    /// </summary>
    public sealed class RichTextTicketTests
    {
        private const string OnePixelPng = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

        private sealed record Made(string Code, Guid Standard);

        private static async Task<Made> NewProjectAsync(ApiHost host, Guid workers)
        {
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "R" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var made = (await admin.Api.Post<ProjectCreatedDto>("api/Projects", new CreateProjectRequest("Project " + code, code, admin.Id,
                form.Types.Select(t => t.Id).ToList(), form.Workflows[0].Id, [Who.Department(workers)]))).Ok();
            return new Made(made.Code, form.Types.First(t => t.Kind == "Standard").Id);
        }

        private static async Task<TicketCreatedDto> TicketAsync(Person who, Made project, string title, string? description = null) =>
            (await who.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(project.Standard, title, description, null, null, null, null))).Ok();

        private static string Doc(params JsonNode[] blocks) => new JsonObject { ["v"] = 1, ["blocks"] = new JsonArray(blocks) }.ToJsonString();

        private static JsonObject Paragraph(params JsonNode[] content) => new() { ["type"] = "paragraph", ["content"] = new JsonArray(content) };

        private static JsonObject Text(string text) => new() { ["text"] = text };

        private static JsonObject TableOf(params JsonNode[] cellContent) => new()
        {
            ["type"] = "table",
            ["header"] = false,
            ["rows"] = new JsonArray(new JsonArray(cellContent.Select(c => (JsonNode)new JsonObject { ["blocks"] = new JsonArray(Paragraph(c)) }).ToArray()))
        };

        [Theory, ClassData(typeof(Engines))]
        public async Task What_a_text_may_not_hold_is_refused_and_nothing_of_it_is_kept(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Careful writers");
            var project = await NewProjectAsync(host, team.Department.Id);
            var ticket = await TicketAsync(team.Member, project, "Clean text only");
            var unsafeLink = Doc(Paragraph(new JsonObject { ["text"] = "open", ["link"] = "javascript:alert(1)" }));
            Assert.Equal(HttpStatusCode.BadRequest, (await team.Member.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}",
                new SetTicketFieldRequest("description", unsafeLink))).Status);
            Assert.Equal(HttpStatusCode.BadRequest, (await team.Member.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/Comments",
                new SaveCommentRequest(Doc(new JsonObject { ["type"] = "script", ["text"] = "x" })))).Status);
            var shown = (await team.Member.Api.Get<TicketDto>($"api/Tickets/{ticket.Key}")).Ok();
            Assert.Null(shown.Description);
            Assert.Empty(shown.Comments);
            Assert.Equal(HttpStatusCode.BadRequest, (await team.Member.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(project.Standard, "Bad", unsafeLink, null, null, null, null))).Status);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_mention_in_a_table_is_heard_and_words_in_a_table_or_code_are_found(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Table writers");
            var project = await NewProjectAsync(host, team.Department.Id);
            var ticket = await TicketAsync(team.Member, project, "Who does what");
            var inCell = "spinel" + ApiHost.Unique().Replace("-", "");
            var inCode = "topaz" + ApiHost.Unique().Replace("-", "");
            var body = Doc(TableOf(Text(inCell), new JsonObject { ["mention"] = team.Manager.Id.ToString() }),
                new JsonObject { ["type"] = "code", ["text"] = $"run {inCode}" });
            var saved = (await team.Member.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/Comments", new SaveCommentRequest(body))).Ok();
            Assert.Contains(saved.Mentions, m => m.Id == team.Manager.Id);

            var heard = (await team.Manager.Api.Get<NotificationsDto>("api/Notifications")).Ok();
            Assert.Contains(heard.Items, n => n.TicketKey == ticket.Key && n.Kind == "Mentioned" && n.Text!.Contains(inCell));

            var found = await SearchAsync(team.Member, inCode, ticket.Key);
            if (found is null)
            {
                Assert.Equal("SqlServer", engine); // only a SQL Server without Full-Text Search cannot search
                return;
            }
            Assert.Contains(found.Tickets, t => t.Key == ticket.Key);
            Assert.Contains((await SearchAsync(team.Member, inCell, ticket.Key))!.Tickets, t => t.Key == ticket.Key);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_image_in_a_text_is_one_of_the_ticket_s_own_pictures(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Picture takers");
            var project = await NewProjectAsync(host, team.Department.Id);
            var ticket = await TicketAsync(team.Member, project, "With a screenshot");
            var picture = (await team.Member.Api.PostFile<UploadedFileDto>("api/Files?attachment=true", "shot.png", Convert.FromBase64String(OnePixelPng))).Ok();
            var withImage = Doc(Paragraph(Text("Look:")), new JsonObject { ["type"] = "image", ["file"] = picture.Id.ToString() });
            // Not attached to the ticket yet: refused.
            Assert.Equal(HttpStatusCode.BadRequest, (await team.Member.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}",
                new SetTicketFieldRequest("description", withImage))).Status);
            (await team.Member.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/Files", new AddTicketFilesRequest([picture.Id]))).Ok();
            var shown = (await team.Member.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}", new SetTicketFieldRequest("description", withImage))).Ok();
            Assert.Contains(picture.Id.ToString(), shown.Description);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_plain_text_is_kept_and_read_as_it_was(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Plain writers");
            var project = await NewProjectAsync(host, team.Department.Id);
            var plain = $"Steps:\n1. open it\n\nAsk <@{team.Manager.Id}>";
            var ticket = await TicketAsync(team.Member, project, "Written plainly", plain);
            var shown = (await team.Member.Api.Get<TicketDto>($"api/Tickets/{ticket.Key}")).Ok();
            Assert.Equal(plain, shown.Description);
            Assert.Contains(shown.Mentions, m => m.Id == team.Manager.Id);
        }

        // The full-text index takes what is written a moment later: asked again a few times; null when search is not there.
        private static async Task<SearchResultDto?> SearchAsync(Person who, string words, string key)
        {
            SearchResultDto found = new();
            for (var i = 0; i < 20; i++)
            {
                found = (await who.Api.Get<SearchResultDto>($"api/Search?q={Uri.EscapeDataString(words)}")).Ok();
                if (!found.Available)
                    return null;
                if (found.Tickets.Any(t => t.Key == key))
                    return found;
                await Task.Delay(500);
            }
            return found;
        }
    }
}
