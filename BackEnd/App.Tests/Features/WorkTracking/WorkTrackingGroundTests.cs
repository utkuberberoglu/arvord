using App.Application.Features.Files;
using App.Application.Features.Projects;
using App.Application.Features.Search;
using App.Domain.Entities;
using App.Repositories;
using App.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// The work tracker's ground for full parity (2026-11-06, phase P0 of the parity plan; BackEnd/CLAUDE.md "Ticket
    /// tracking"): words find tickets by their title, description and comments - never in a project the caller cannot
    /// browse; a ticket takes any file but one that runs; a change of a project is told on the live connection to the people
    /// who can browse it, and to nobody else; a unique index counts empty values as equal on every database (as SQL Server
    /// always did), so a second company workflow of one name is refused by the database itself.
    /// </summary>
    public sealed class WorkTrackingGroundTests
    {
        private sealed record Project(string Code, Guid Id, Guid StandardType, Person Admin);

        private static async Task<Project> NewProjectAsync(ApiHost host, Guid workersDepartment)
        {
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "G" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var made = (await admin.Api.Post<ProjectCreatedDto>("api/Projects",
                new CreateProjectRequest("Project " + code, code, admin.Id, form.Types.Select(t => t.Id).ToList(), form.Workflows[0].Id,
                    [Who.Department(workersDepartment)]))).Ok();
            var board = (await admin.Api.Get<BoardDto>($"api/Projects/{made.Code}/Board")).Ok();
            return new Project(made.Code, board.Project!.Id, form.Types.First(t => t.Kind == "Standard").Id, admin);
        }

        private static async Task<TicketCreatedDto> NewTicketAsync(Person who, Project project, string title, string? description = null) =>
            (await who.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(project.StandardType, title, description, null, null, null, null))).Ok();

        // The full-text index takes what is written a moment later (SQL Server fills it in the background): asked again a few times.
        private static async Task<SearchResultDto> SearchAsync(Person who, string words, Func<SearchResultDto, bool> until)
        {
            SearchResultDto found = new();
            for (var i = 0; i < 20; i++)
            {
                found = (await who.Api.Get<SearchResultDto>($"api/Search?q={Uri.EscapeDataString(words)}")).Ok();
                if (!found.Available || until(found))
                    return found;
                await Task.Delay(500);
            }
            return found;
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Words_find_a_ticket_by_its_text_or_a_comment_and_never_in_a_project_one_cannot_browse(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Searchers");
            var outsider = await host.NewPersonAsync(null, "Outsider");
            var project = await NewProjectAsync(host, team.Department.Id);
            var inText = "obsidian" + ApiHost.Unique().Replace("-", "");
            var inComment = "peridot" + ApiHost.Unique().Replace("-", "");
            var described = await NewTicketAsync(team.Member, project, "Plain title", $"Steps: open the {inText} report");
            var commented = await NewTicketAsync(team.Member, project, "Another one");
            (await team.Member.Api.Post<TicketDto>($"api/Tickets/{commented.Key}/Comments", new SaveCommentRequest($"Seen in {inComment} too"))).Ok();

            var byText = await SearchAsync(team.Member, inText, r => r.Tickets.Any(t => t.Key == described.Key));
            if (!byText.Available)
            {
                Assert.Equal("SqlServer", engine); // only a SQL Server without Full-Text Search says so - and must say it
                return;
            }
            Assert.Contains(byText.Tickets, t => t.Key == described.Key);
            var byComment = await SearchAsync(team.Member, inComment, r => r.Tickets.Any(t => t.Key == commented.Key));
            Assert.Contains(byComment.Tickets, t => t.Key == commented.Key);
            // A changed title is found by its new words.
            var renamed = "zircon" + ApiHost.Unique().Replace("-", "");
            (await team.Member.Api.Put<TicketDto>($"api/Tickets/{commented.Key}", new SetTicketFieldRequest("title", $"Now {renamed}"))).Ok();
            Assert.Contains((await SearchAsync(team.Member, renamed, r => r.Tickets.Any(t => t.Key == commented.Key))).Tickets, t => t.Key == commented.Key);
            // Someone who cannot browse the project never finds its tickets.
            Assert.DoesNotContain((await outsider.Api.Get<SearchResultDto>($"api/Search?q={Uri.EscapeDataString(inText)}")).Ok().Tickets,
                t => t.Key == described.Key);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_ticket_takes_any_file_but_one_that_runs(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Attachers");
            var project = await NewProjectAsync(host, team.Department.Id);
            var ticket = await NewTicketAsync(team.Member, project, "With a document");

            var pdf = (await team.Member.Api.PostFile<UploadedFileDto>("api/Files?attachment=true", "steps.pdf",
                Encoding.ASCII.GetBytes("%PDF-1.4\n% a small document\n"))).Ok();
            var attached = (await team.Member.Api.Post<TicketDto>($"api/Tickets/{ticket.Key}/Files", new AddTicketFilesRequest([pdf.Id]))).Ok();
            var file = Assert.Single(attached.Files);
            Assert.Equal("steps.pdf", file.Name);
            Assert.False(file.IsImage);
            Assert.True(file.Size > 0);

            Assert.False((await team.Member.Api.PostFile<UploadedFileDto>("api/Files?attachment=true", "setup.exe",
                [(byte)'M', (byte)'Z', 0x90, 0x00, 0x03])).IsSuccess, "a program is never attached");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_change_is_told_to_those_who_can_browse_the_project_and_to_nobody_else(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Watchers of the board");
            var outsider = await host.NewPersonAsync(null, "Outsider");
            var project = await NewProjectAsync(host, team.Department.Id);
            var ticket = await NewTicketAsync(team.Manager, project, "Moves on");
            await using var memberLive = await Live.OpenAsync(host, team.Member);
            await using var outsiderLive = await Live.OpenAsync(host, outsider);

            (await team.Manager.Api.Put<TicketDto>($"api/Tickets/{ticket.Key}", new SetTicketFieldRequest("title", "Moves on, renamed"))).Ok();

            var news = await memberLive.WaitForAsync(TicketNewsTypes.Changed, n => n.Id("projectId") == project.Id);
            Assert.NotNull(news);
            Assert.Equal(ticket.Id, news!.Id("ticketId"));
            Assert.Null(await outsiderLive.WaitForAsync(TicketNewsTypes.Changed, milliseconds: 1500));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_unique_index_counts_empty_values_as_equal_on_every_database(string engine)
        {
            var host = await Hosts.For(engine);
            await host.Admin(); // the database is made and set up
            using var scope = host.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var status = db.Set<TicketStatus>().Select(s => s.Id).First();
            var name = "Template " + ApiHost.Unique();
            // Two company workflows (no project) of one name, written past the services: the database itself refuses the second.
            const string insert = "INSERT INTO \"TicketWorkflows\" (\"Id\", \"Name\", \"InitialStatusId\") VALUES ({0}, {1}, {2})";
            await db.Database.ExecuteSqlRawAsync(insert, Guid.NewGuid(), name, status);
            await Assert.ThrowsAnyAsync<System.Data.Common.DbException>(() => db.Database.ExecuteSqlRawAsync(insert, Guid.NewGuid(), name, status));
        }
    }
}
