using App.Application.Features.CodeHosts;
using App.Application.Features.Projects;
using App.Application.Features.Settings;
using App.Testing;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace App.Tests.Features.WorkTracking
{
    /// <summary>
    /// The code host (README "To do" 6 G; BackEnd/CLAUDE.md "The code host"): an administrator chooses GitHub, GitLab or Azure DevOps in
    /// Company settings, which shows the hooks' address and a secret the server made (nobody else sees them); a hook is taken only signed
    /// with that secret, and refused while no host is chosen; a commit, branch or request is written when it names a ticket by its key
    /// and shows on the ticket, a request's later state changes its row, one naming no ticket is not written, a deleted branch goes; a
    /// version sums its tickets' development; a new secret refuses the old one. The test sets the company's code host back to none.
    /// </summary>
    public sealed class CodeHostTests
    {
        private static Dictionary<string, string> GitHub(string secret, string eventName, byte[] body) => new()
        {
            ["X-GitHub-Event"] = eventName,
            ["X-Hub-Signature-256"] = "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body))
        };

        // The hosts' bodies as JSON with their own names (snake_case on GitHub and GitLab).
        private static byte[] Body(object body) => JsonSerializer.SerializeToUtf8Bytes(body);

        private static byte[] Push(string repository, string branch, bool deleted, params (string Id, string Message)[] commits) => Body(new
        {
            @ref = "refs/heads/" + branch,
            deleted,
            repository = new { full_name = repository, html_url = "https://github.com/" + repository },
            commits = commits.Select(c => new
            {
                id = c.Id, message = c.Message, url = $"https://github.com/{repository}/commit/{c.Id}", timestamp = "2026-12-10T09:00:00Z", author = new { name = "Ada" }
            })
        });

        private static byte[] PullRequest(string repository, string title, string branch, string state, bool merged) => Body(new
        {
            action = "x",
            repository = new { full_name = repository },
            pull_request = new
            {
                number = 5, title, html_url = $"https://github.com/{repository}/pull/5", state, merged, created_at = "2026-12-10T09:30:00Z",
                user = new { login = "ada" }, head = new { @ref = branch }, @base = new { @ref = "main" }
            }
        });

        [Theory, ClassData(typeof(Engines))]
        public async Task Hooks_signed_with_the_secret_bring_development_to_the_tickets_they_name(string engine)
        {
            var host = await Hosts.For(engine);
            var team = await host.NewTeamAsync("Coders");
            var admin = await host.Admin();
            var form = (await admin.Api.Get<NewProjectFormDto>("api/Projects/NewForm")).Ok();
            var code = "C" + ApiHost.Unique().ToUpperInvariant()[..5].Replace("-", "");
            var project = (await admin.Api.Post<ProjectCreatedDto>("api/Projects", new CreateProjectRequest("Project " + code, code, admin.Id,
                form.Types.Select(t => t.Id).ToList(), form.Workflows[0].Id, [Who.Department(team.Department.Id)]))).Ok();
            var standard = form.Types.First(t => t.Kind == "Standard").Id;
            var key = (await team.Member.Api.Post<TicketCreatedDto>($"api/Projects/{project.Code}/Tickets",
                new CreateTicketRequest(standard, "Log in", null, null, null, null, null))).Ok().Key;
            var repository = "acme/" + ApiHost.Unique();
            var branch = $"feature/{key.ToLowerInvariant()}-login";
            var anonymous = host.Anonymous();
            var push = Push(repository, branch, false, ("c1", $"Log in with e-mail\n\nCloses {key}"), ("c2", "chore: tidy"));

            (await anonymous.PostBytes<CodeHookDto>("api/CodeHost/Hook", push, GitHub("anything", "push", push))).Refused(HttpStatusCode.NotFound);
            try
            {
                var settings = (await admin.Api.Put<CodeHostDto>("api/CompanySettings/CodeHost", new SaveCodeHostRequest("GitHub"))).Ok();
                Assert.Equal("GitHub", settings.Kind);
                var secret = Assert.IsType<string>(settings.Secret);
                Assert.True(settings.HookAddress is null || settings.HookAddress.EndsWith("/api/CodeHost/Hook", StringComparison.Ordinal));
                Assert.Equal(secret, (await admin.Api.Get<CompanySettingsDto>("api/CompanySettings")).Ok().CodeHost.Secret);
                (await team.Member.Api.Get<CompanySettingsDto>("api/CompanySettings")).Refused(HttpStatusCode.Forbidden);
                (await admin.Api.Put<CodeHostDto>("api/CompanySettings/CodeHost", new SaveCodeHostRequest("Bitbucket"))).Refused(HttpStatusCode.BadRequest);

                // Unsigned or signed with another secret: refused, nothing written.
                (await anonymous.PostBytes<CodeHookDto>("api/CodeHost/Hook", push, GitHub("wrong", "push", push))).Refused(HttpStatusCode.Unauthorized);
                Assert.Null((await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Development);

                // The branch names the ticket, one commit does too; "chore: tidy" names none and is not written.
                var taken = (await anonymous.PostBytes<CodeHookDto>("api/CodeHost/Hook", push, GitHub(secret, "push", push))).Ok();
                Assert.Equal((2, 1), (taken.Items, taken.Tickets));
                var development = Assert.IsType<TicketDevelopmentDto>((await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Development);
                Assert.Equal(branch, Assert.Single(development.Branches).Ref);
                Assert.Equal(("c1", "Log in with e-mail", 1), (Assert.Single(development.Commits).Ref, development.Commits[0].Title, development.CommitCount));
                // The same push again changes nothing.
                Assert.Equal(0, (await anonymous.PostBytes<CodeHookDto>("api/CodeHost/Hook", push, GitHub(secret, "push", push))).Ok().Items);

                // A pull request opened, then merged: one row, its state followed.
                var opened = PullRequest(repository, "Log in", branch, "open", false);
                (await anonymous.PostBytes<CodeHookDto>("api/CodeHost/Hook", opened, GitHub(secret, "pull_request", opened))).Ok();
                Assert.Equal("Open", Assert.Single((await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Development!.Requests).State);
                var merged = PullRequest(repository, "Log in", branch, "closed", true);
                (await anonymous.PostBytes<CodeHookDto>("api/CodeHost/Hook", merged, GitHub(secret, "pull_request", merged))).Ok();
                Assert.Equal("Merged", Assert.Single((await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Development!.Requests).State);

                // A version sums its tickets' development.
                var versions = (await admin.Api.Put<ProjectReleasesDto>($"api/Projects/{project.Code}/Versions",
                    new SaveVersionsRequest([new VersionRequest(null, "1.0", null, null, null, false)]))).Ok();
                var version = versions.Versions.Single(v => v.Name == "1.0").Id;
                (await team.Member.Api.Put<TicketDto>($"api/Tickets/{key}/Versions", new SetTicketVersionsRequest("Fix", [version]))).Ok();
                var summed = Assert.IsType<VersionDevelopmentDto>((await admin.Api.Get<VersionReportDto>($"api/Projects/{project.Code}/Reports/Version?version={version}")).Ok().Development);
                Assert.Equal((1, 1, 0, 1), (summed.Commits, summed.Branches, summed.OpenRequests, summed.MergedRequests));

                // The branch deleted on the host goes from the ticket.
                var deleted = Push(repository, branch, true);
                (await anonymous.PostBytes<CodeHookDto>("api/CodeHost/Hook", deleted, GitHub(secret, "push", deleted))).Ok();
                Assert.Empty((await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Development!.Branches);

                // A new secret: the old one is refused.
                var renewed = (await admin.Api.Post<CodeHostDto>("api/CompanySettings/CodeHost/Secret")).Ok();
                Assert.NotEqual(secret, renewed.Secret);
                (await anonymous.PostBytes<CodeHookDto>("api/CodeHost/Hook", push, GitHub(secret, "push", push))).Refused(HttpStatusCode.Unauthorized);

                // GitLab sends the secret as its token, Azure DevOps in the header its service hook is given.
                var gitLab = (await admin.Api.Put<CodeHostDto>("api/CompanySettings/CodeHost", new SaveCodeHostRequest("GitLab"))).Ok();
                Assert.Equal(renewed.Secret, gitLab.Secret);
                var mergeRequest = Body(new
                {
                    object_kind = "merge_request",
                    user = new { name = "Ada" },
                    project = new { path_with_namespace = repository },
                    object_attributes = new
                    {
                        iid = 8, title = key + " Remember me", url = $"https://gitlab.example.com/{repository}/-/merge_requests/8", state = "opened",
                        source_branch = "remember", target_branch = "main", created_at = "2026-12-10 10:00:00 UTC"
                    }
                });
                (await anonymous.PostBytes<CodeHookDto>("api/CodeHost/Hook", mergeRequest, new Dictionary<string, string> { ["X-Gitlab-Token"] = gitLab.Secret! })).Ok();
                var azure = (await admin.Api.Put<CodeHostDto>("api/CompanySettings/CodeHost", new SaveCodeHostRequest("AzureDevOps"))).Ok();
                var pullRequest = Body(new
                {
                    eventType = "git.pullrequest.created",
                    resource = new
                    {
                        repository = new { name = "shop", remoteUrl = "https://dev.azure.com/acme/web/_git/shop", project = new { name = repository } },
                        pullRequestId = 3, title = key + " Sign out", status = "active", sourceRefName = "refs/heads/sign-out", targetRefName = "refs/heads/main",
                        creationDate = "2026-12-10T11:00:00Z", createdBy = new { displayName = "Ada" }
                    }
                });
                (await anonymous.PostBytes<CodeHookDto>("api/CodeHost/Hook", pullRequest, new Dictionary<string, string> { [azure.SecretHeader] = azure.Secret! })).Ok();
                Assert.Equal(3, (await team.Member.Api.Get<TicketDto>($"api/Tickets/{key}")).Ok().Development!.Requests.Count);
            }
            finally
            {
                (await admin.Api.Put<CodeHostDto>("api/CompanySettings/CodeHost", new SaveCodeHostRequest(null))).Ok();
            }
            Assert.Null((await admin.Api.Get<CompanySettingsDto>("api/CompanySettings")).Ok().CodeHost.Kind);
        }
    }
}
