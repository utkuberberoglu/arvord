using App.Application.Features.CodeHosts;
using App.Application.Features.Projects;
using App.Domain.Entities;
using System.Security.Cryptography;
using System.Text;

namespace App.Tests.Rules
{
    /// <summary>
    /// The code hosts' hooks as BackEnd/CLAUDE.md "The code host" writes them (README "To do" 6 G): a text names a ticket by a key -
    /// a code's shape, "-", a number not starting with 0, not inside a longer word or number -, in capitals, each once; GitHub signs a
    /// hook with an HMAC-SHA256 of its body (X-Hub-Signature-256), GitLab and Azure DevOps send the secret itself (X-Gitlab-Token,
    /// X-Hook-Secret); a push tells of its branch (gone when deleted) and its commits (the first line as the title, the whole message
    /// searched for keys), a tag tells of nothing; a pull / merge request of its number, title, branches and state - merged, closed
    /// without merging, else open; times are UTC; a body that is not JSON is a problem.
    /// </summary>
    public sealed class CodeHostHookTests
    {
        private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

        private static CodeHostHook Hook(string json, params (string Name, string Value)[] headers) =>
            new(headers.ToDictionary(h => h.Name, h => h.Value, StringComparer.OrdinalIgnoreCase), Encoding.UTF8.GetBytes(json));

        private static List<CodeEvent> Read(string kind, CodeHostHook hook)
        {
            var (events, problem) = CodeHostHooks.Read(kind, hook, Now);
            Assert.Null(problem);
            return events;
        }

        [Fact]
        public void A_text_names_tickets_by_their_keys_in_capitals_once()
        {
            Assert.Equal(["ERP-12", "OPS-3"], TicketKeys.In("Fix ERP-12 and erp-12; see feature/OPS-3-login, not ERP-012 nor X-0 nor 4ERP-5 nor ERP-77777777777"));
            Assert.Empty(TicketKeys.In(null));
            Assert.Empty(TicketKeys.In("no keys here"));
        }

        [Fact]
        public void GitHub_signs_with_an_hmac_of_the_body_the_others_send_the_secret()
        {
            const string body = "{\"zen\":\"Keep it simple.\"}";
            var signature = "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes("s3cret"), Encoding.UTF8.GetBytes(body)));
            Assert.True(CodeHostHooks.IsSigned(CodeHostKinds.GitHub, "s3cret", Hook(body, ("X-Hub-Signature-256", signature))));
            Assert.True(CodeHostHooks.IsSigned(CodeHostKinds.GitHub, "s3cret", Hook(body, ("x-hub-signature-256", signature.ToUpperInvariant().Replace("SHA256=", "sha256=")))));
            Assert.False(CodeHostHooks.IsSigned(CodeHostKinds.GitHub, "other", Hook(body, ("X-Hub-Signature-256", signature))));
            Assert.False(CodeHostHooks.IsSigned(CodeHostKinds.GitHub, "s3cret", Hook(body + " ", ("X-Hub-Signature-256", signature))));
            Assert.False(CodeHostHooks.IsSigned(CodeHostKinds.GitHub, "s3cret", Hook(body)));
            Assert.True(CodeHostHooks.IsSigned(CodeHostKinds.GitLab, "s3cret", Hook(body, ("X-Gitlab-Token", "s3cret"))));
            Assert.False(CodeHostHooks.IsSigned(CodeHostKinds.GitLab, "s3cret", Hook(body, ("X-Gitlab-Token", "s3cre"))));
            Assert.True(CodeHostHooks.IsSigned(CodeHostKinds.AzureDevOps, "s3cret", Hook(body, (CodeHostHooks.AzureSecretHeader, "s3cret"))));
            Assert.False(CodeHostHooks.IsSigned(CodeHostKinds.AzureDevOps, "s3cret", Hook(body, ("X-Gitlab-Token", "s3cret"))));
        }

        [Fact]
        public void A_GitHub_push_tells_of_its_branch_and_commits_a_tag_of_nothing()
        {
            const string push = """
                {"ref":"refs/heads/feature/ERP-1-login","deleted":false,
                 "repository":{"full_name":"acme/shop","html_url":"https://github.com/acme/shop"},
                 "commits":[{"id":"a1b2c3","message":"Log in with e-mail\n\nCloses ERP-1","url":"https://github.com/acme/shop/commit/a1b2c3",
                             "timestamp":"2026-12-10T10:00:00+03:00","author":{"name":"Ada"}}]}
                """;
            var events = Read(CodeHostKinds.GitHub, Hook(push, ("X-GitHub-Event", "push")));
            var branch = Assert.Single(events, e => e.Kind == CodeItemKinds.Branch);
            Assert.Equal(("acme/shop", "feature/ERP-1-login", "https://github.com/acme/shop/tree/feature/ERP-1-login", false),
                (branch.Repository, branch.Ref, branch.Url, branch.Gone));
            var commit = Assert.Single(events, e => e.Kind == CodeItemKinds.Commit);
            Assert.Equal(("a1b2c3", "Log in with e-mail", "Ada", new DateTime(2026, 12, 10, 7, 0, 0, DateTimeKind.Utc)), (commit.Ref, commit.Title, commit.Author, commit.At));
            Assert.Contains("ERP-1", commit.Words);

            var deleted = push.Replace("\"deleted\":false", "\"deleted\":true");
            Assert.True(Assert.Single(Read(CodeHostKinds.GitHub, Hook(deleted, ("X-GitHub-Event", "push"))), e => e.Kind == CodeItemKinds.Branch).Gone);
            Assert.Empty(Read(CodeHostKinds.GitHub, Hook(push.Replace("refs/heads/", "refs/tags/"), ("X-GitHub-Event", "push"))));
            Assert.Empty(Read(CodeHostKinds.GitHub, Hook("{\"zen\":\"x\",\"repository\":{\"full_name\":\"acme/shop\"}}", ("X-GitHub-Event", "ping"))));
        }

        [Fact]
        public void A_GitHub_pull_request_is_merged_closed_or_open()
        {
            static string Request(string state, bool merged) => """
                {"action":"closed","repository":{"full_name":"acme/shop"},
                 "pull_request":{"number":42,"title":"ERP-1 Log in","html_url":"https://github.com/acme/shop/pull/42","state":"STATE",
                                 "merged":MERGED,"created_at":"2026-12-09T08:00:00Z","user":{"login":"ada"},
                                 "head":{"ref":"feature/ERP-1-login"},"base":{"ref":"main"}}}
                """.Replace("STATE", state).Replace("MERGED", merged ? "true" : "false");
            var merged = Assert.Single(Read(CodeHostKinds.GitHub, Hook(Request("closed", true), ("X-GitHub-Event", "pull_request"))));
            Assert.Equal((CodeItemKinds.Request, "42", "ERP-1 Log in", CodeRequestStates.Merged, "feature/ERP-1-login", "main", "ada"),
                (merged.Kind, merged.Ref, merged.Title, merged.State, merged.SourceBranch, merged.TargetBranch, merged.Author));
            Assert.Equal(CodeRequestStates.Closed, Assert.Single(Read(CodeHostKinds.GitHub, Hook(Request("closed", false), ("X-GitHub-Event", "pull_request")))).State);
            Assert.Equal(CodeRequestStates.Open, Assert.Single(Read(CodeHostKinds.GitHub, Hook(Request("open", false), ("X-GitHub-Event", "pull_request")))).State);
        }

        [Fact]
        public void GitLab_pushes_and_merge_requests()
        {
            const string push = """
                {"object_kind":"push","ref":"refs/heads/ERP-2-fix","before":"0000000000000000000000000000000000000000","after":"b2c3d4",
                 "project":{"path_with_namespace":"acme/shop","web_url":"https://gitlab.example.com/acme/shop"},
                 "commits":[{"id":"b2c3d4","message":"ERP-2 Fix the total","url":"https://gitlab.example.com/acme/shop/-/commit/b2c3d4",
                             "timestamp":"2026-12-10T09:00:00Z","author":{"name":"Ada"}}]}
                """;
            var events = Read(CodeHostKinds.GitLab, Hook(push));
            Assert.Equal("https://gitlab.example.com/acme/shop/-/tree/ERP-2-fix", Assert.Single(events, e => e.Kind == CodeItemKinds.Branch).Url);
            Assert.Equal("ERP-2 Fix the total", Assert.Single(events, e => e.Kind == CodeItemKinds.Commit).Title);
            var gone = push.Replace("\"after\":\"b2c3d4\"", "\"after\":\"0000000000000000000000000000000000000000\"");
            Assert.True(Assert.Single(Read(CodeHostKinds.GitLab, Hook(gone)), e => e.Kind == CodeItemKinds.Branch).Gone);

            const string request = """
                {"object_kind":"merge_request","user":{"name":"Ada"},"project":{"path_with_namespace":"acme/shop"},
                 "object_attributes":{"iid":7,"title":"Fix the total","url":"https://gitlab.example.com/acme/shop/-/merge_requests/7","state":"merged",
                                      "source_branch":"ERP-2-fix","target_branch":"main","created_at":"2026-12-10 09:15:00 UTC"}}
                """;
            var merged = Assert.Single(Read(CodeHostKinds.GitLab, Hook(request)));
            Assert.Equal(("7", CodeRequestStates.Merged, new DateTime(2026, 12, 10, 9, 15, 0, DateTimeKind.Utc)), (merged.Ref, merged.State, merged.At));
            Assert.Contains("ERP-2", merged.Words); // the source branch names it
        }

        [Fact]
        public void Azure_DevOps_pushes_and_pull_requests()
        {
            const string push = """
                {"eventType":"git.push","resource":{
                  "repository":{"name":"shop","remoteUrl":"https://dev.azure.com/acme/web/_git/shop","project":{"name":"web"}},
                  "refUpdates":[{"name":"refs/heads/ERP-3","oldObjectId":"0000000000000000000000000000000000000000","newObjectId":"c3d4e5"}],
                  "commits":[{"commitId":"c3d4e5","comment":"ERP-3 Add the menu","author":{"name":"Ada","date":"2026-12-10T08:00:00Z"}}]}}
                """;
            var events = Read(CodeHostKinds.AzureDevOps, Hook(push));
            var branch = Assert.Single(events, e => e.Kind == CodeItemKinds.Branch);
            Assert.Equal(("web/shop", "https://dev.azure.com/acme/web/_git/shop?version=GBERP-3"), (branch.Repository, branch.Url));
            Assert.Equal("https://dev.azure.com/acme/web/_git/shop/commit/c3d4e5", Assert.Single(events, e => e.Kind == CodeItemKinds.Commit).Url);

            const string request = """
                {"eventType":"git.pullrequest.merged","resource":{
                  "repository":{"name":"shop","remoteUrl":"https://dev.azure.com/acme/web/_git/shop","project":{"name":"web"}},
                  "pullRequestId":9,"title":"ERP-3 Add the menu","status":"completed","sourceRefName":"refs/heads/ERP-3","targetRefName":"refs/heads/main",
                  "creationDate":"2026-12-10T08:30:00Z","createdBy":{"displayName":"Ada"}}}
                """;
            var merged = Assert.Single(Read(CodeHostKinds.AzureDevOps, Hook(request)));
            Assert.Equal(("9", CodeRequestStates.Merged, "ERP-3", "main", "https://dev.azure.com/acme/web/_git/shop/pullrequest/9"),
                (merged.Ref, merged.State, merged.SourceBranch, merged.TargetBranch, merged.Url));
            Assert.Equal(CodeRequestStates.Closed, Assert.Single(Read(CodeHostKinds.AzureDevOps, Hook(request.Replace("completed", "abandoned")))).State);
        }

        [Fact]
        public void A_body_that_is_not_json_is_a_problem()
        {
            Assert.NotNull(CodeHostHooks.Read(CodeHostKinds.GitHub, Hook("not json", ("X-GitHub-Event", "push")), Now).Problem);
            Assert.NotNull(CodeHostHooks.Read(CodeHostKinds.GitLab, Hook("[1,2]"), Now).Problem);
        }
    }
}
