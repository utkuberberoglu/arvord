using App.Application.Features.Engine;
using App.Application.Features.Files;
using App.Application.Features.PageDesigner;
using App.Application.Features.Tasks;
using App.Testing;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// Files (README "To do" 8, BackEnd/CLAUDE.md "Files", user decisions 2026-11-20): a form's Files field takes any file but
    /// one that runs - a picture is shown, any other file goes to the screen as not a picture, with its size; a field holds
    /// at most Files:MaxPerField (20) files; Administration → Files → Check files says which files are missing from the
    /// folder or changed since they were uploaded, and only an administrator may run it.
    /// </summary>
    public sealed class FileFieldTests
    {
        // A PNG's first bytes are all that tell a picture.
        private static readonly byte[] PngHead = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

        // Start (Send) -> Review (the reviewer: Approve)
        private static async Task<(ProcessDesign Process, Person Reviewer, Guid Field)> ProcessAsync(ApiHost host)
        {
            var reviewer = await host.NewPersonAsync(null, "Reviewer");
            var admin = await host.Admin();
            var process = await (await (await ProcessDesign.CreateAsync(admin, "Claim"))
                .AddActionAsync("Start", "Send"))
                .AddPathToNewStepAsync("Start", "Send", "Review", Who.Person(reviewer.Id));
            await process.AddActionAsync("Review", "Approve");
            var page = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Fields", new SaveFieldRequest("Receipts", FieldDataTypes.Files))).Ok();
            await process.GoLiveAsync();
            return (process, reviewer, page.Fields.Single(f => f.Label == "Receipts").Id);
        }

        private static byte[] Unique(string text) => Encoding.UTF8.GetBytes($"{text} {Guid.NewGuid()}");

        private static object Sent(UploadedFileDto file) => new { id = file.Id, name = file.Name, url = file.Url };

        [Theory, ClassData(typeof(Engines))]
        public async Task A_files_field_takes_any_file_but_one_that_runs(string engine)
        {
            var host = await Hosts.For(engine);
            var (process, reviewer, field) = await ProcessAsync(host);
            var person = await host.NewPersonAsync(null);

            var notes = Unique("the receipt's notes");
            var document = (await person.Api.PostFile<UploadedFileDto>("api/Files?attachment=true", "notes.txt", notes)).Ok();
            Assert.False(document.IsImage);
            Assert.Equal(notes.Length, document.Size);
            var picture = (await person.Api.PostFile<UploadedFileDto>("api/Files?attachment=true", "receipt.png", [.. PngHead, .. Unique("pixels")])).Ok();
            Assert.True(picture.IsImage);
            (await person.Api.PostFile<UploadedFileDto>("api/Files?attachment=true", "setup.exe", Unique("a program"))).Refused(HttpStatusCode.BadRequest);

            var started = await person.StartAsync(process, "Send", new() { [field] = new[] { Sent(document), Sent(picture) } });
            var task = await reviewer.TaskAsync(started.InstanceId, "Review");
            var shown = (await reviewer.Api.Get<TaskDto>($"api/Tasks/{task.StepId}")).Ok().Fields.Single(f => f.FieldId == field);
            var files = Assert.IsType<JsonElement>(shown.Value).EnumerateArray().ToList();
            Assert.Equal(2, files.Count);
            Assert.Equal("notes.txt", files[0].GetProperty("name").GetString());
            Assert.False(files[0].GetProperty("isImage").GetBoolean());
            Assert.Equal(notes.Length, files[0].GetProperty("size").GetInt64());
            Assert.True(files[1].GetProperty("isImage").GetBoolean());
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_files_field_holds_at_most_twenty_files(string engine)
        {
            var host = await Hosts.For(engine);
            var (process, _, field) = await ProcessAsync(host);
            var person = await host.NewPersonAsync(null);
            var files = new List<object>();
            for (var i = 0; i < 21; i++)
                files.Add(Sent((await person.Api.PostFile<UploadedFileDto>("api/Files?attachment=true", $"page-{i}.txt", Unique($"page {i}"))).Ok()));

            var refused = (await person.TryStartAsync(process, "Send", new() { [field] = files })).Refused(HttpStatusCode.BadRequest);
            Assert.Contains(refused, e => e.Contains("at most 20 files"));
            await person.StartAsync(process, "Send", new() { [field] = files.Take(20).ToList() });
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Check_files_says_which_are_missing_or_changed(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var person = await host.NewPersonAsync(null);
            var kept = (await person.Api.PostFile<UploadedFileDto>("api/Files?attachment=true", "kept.txt", Unique("kept"))).Ok();
            var lostContent = Unique("lost");
            var lost = (await person.Api.PostFile<UploadedFileDto>("api/Files?attachment=true", "lost.txt", lostContent)).Ok();
            var changedContent = Unique("changed");
            var changed = (await person.Api.PostFile<UploadedFileDto>("api/Files?attachment=true", "changed.txt", changedContent)).Ok();

            File.Delete(ContentPath(host, lostContent));
            File.WriteAllBytes(ContentPath(host, changedContent), Unique("not what was uploaded"));

            (await person.Api.Post<FileCheckDto>("api/Files/Check")).Refused(HttpStatusCode.Forbidden);
            var check = (await admin.Api.Post<FileCheckDto>("api/Files/Check")).Ok();
            Assert.Contains(check.Problems, p => p.FileId == lost.Id && p.Problem == "Missing" && p.Name == "lost.txt" && p.UploadedBy == person.Name);
            Assert.Contains(check.Problems, p => p.FileId == changed.Id && p.Problem == "Changed");
            Assert.DoesNotContain(check.Problems, p => p.FileId == kept.Id);
            Assert.True(check.Missing >= 1 && check.Changed >= 1);
        }

        // Where the file store keeps a content (Files:Path empty: App_Data/Files under the API, by its SHA-256).
        private static string ContentPath(ApiHost host, byte[] content)
        {
            var name = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
            return Path.Combine(host.ContentRoot, "App_Data", "Files", name[..2], name);
        }
    }
}
