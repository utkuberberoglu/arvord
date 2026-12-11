using App.Application.Texts;
using App.Domain.Entities;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace App.Application.Features.CodeHosts
{
    /// <summary>A hook as the code host sent it: its headers (any case) and its body as it came, the bytes its signature is over.</summary>
    public sealed record CodeHostHook(IReadOnlyDictionary<string, string> Headers, byte[] Body)
    {
        public string? Header(string name) => Headers.TryGetValue(name, out var value) ? value : null;
    }

    /// <summary>
    /// What a hook tells of one commit, branch or request - a CodeItem's values (Kind, Repository, Ref ...). Gone: the branch was
    /// deleted on the host. Words: where its ticket keys are read (a commit's whole message; a branch's name; a request's title and
    /// source branch).
    /// </summary>
    public sealed record CodeEvent(
        string Kind, string Repository, string Ref, string? Title, string Url, string? Author, string? State,
        string? SourceBranch, string? TargetBranch, DateTime At, bool Gone, string Words);

    /// <summary>
    /// The code hosts' hooks, read (owner, 2026-12-10, README "To do" 6 G): the one place that knows GitHub's, GitLab's and Azure
    /// DevOps's headers and bodies. Signed: GitHub's X-Hub-Signature-256 (HMAC-SHA256 of the body with the secret), GitLab's
    /// X-Gitlab-Token (the secret), Azure DevOps's X-Hook-Secret (the secret, a header the administrator adds to its service hook).
    /// Read: a push - its branch (gone when deleted) and its commits -, a pull / merge request - its number, title, state (merged,
    /// closed, else open) and branches. Tags and any other event: nothing. Pure: no database, no clock (the caller's now).
    /// </summary>
    public static class CodeHostHooks
    {
        /// <summary>The header Azure DevOps sends the secret in (its service hook's "HTTP headers": "X-Hook-Secret: the secret").</summary>
        public const string AzureSecretHeader = "X-Hook-Secret";
        private const string BranchPrefix = "refs/heads/";

        /// <summary>Whether the hook is signed with the secret, the way that host signs.</summary>
        public static bool IsSigned(string kind, string secret, CodeHostHook hook) => kind switch
        {
            CodeHostKinds.GitHub => hook.Header("X-Hub-Signature-256") is string signature
                && Same(signature.Trim().ToLowerInvariant(), "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), hook.Body))),
            CodeHostKinds.GitLab => hook.Header("X-Gitlab-Token") is string token && Same(token, secret),
            CodeHostKinds.AzureDevOps => hook.Header(AzureSecretHeader) is string token && Same(token.Trim(), secret),
            _ => false
        };

        // Compared in the same time whatever matches, so the time tells nothing of the secret.
        private static bool Same(string a, string b) => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));

        /// <summary>What the hook tells of; a body that is not JSON is a problem, an event this does not read tells nothing.</summary>
        public static (List<CodeEvent> Events, string? Problem) Read(string kind, CodeHostHook hook, DateTime now)
        {
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(hook.Body);
            }
            catch (JsonException)
            {
                return ([], Text.Of("codeHost.notJson"));
            }
            using (document)
            {
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    return ([], Text.Of("codeHost.notJson"));
                var events = kind switch
                {
                    CodeHostKinds.GitHub => GitHub(hook.Header("X-GitHub-Event"), root, now),
                    CodeHostKinds.GitLab => GitLab(root, now),
                    CodeHostKinds.AzureDevOps => Azure(root, now),
                    _ => []
                };
                return (events, null);
            }
        }

        // ---- GitHub: X-GitHub-Event "push" / "pull_request" ----------------------------------------

        private static List<CodeEvent> GitHub(string? name, JsonElement root, DateTime now)
        {
            var repository = TextAt(root, "repository", "full_name");
            var web = TextAt(root, "repository", "html_url") ?? string.Empty;
            if (repository is null)
                return [];
            if (name == "push")
            {
                if (Branch(TextAt(root, "ref")) is not string branch)
                    return [];
                var events = new List<CodeEvent> { BranchEvent(repository, branch, $"{web}/tree/{branch}", Bool(root, "deleted"), now) };
                foreach (var commit in Items(root, "commits"))
                    if (CommitEvent(repository, TextAt(commit, "id"), TextAt(commit, "message"), TextAt(commit, "url"), TextAt(commit, "author", "name"),
                        TextAt(commit, "timestamp"), now) is CodeEvent seen)
                        events.Add(seen);
                return events;
            }
            if (name == "pull_request" && root.TryGetProperty("pull_request", out var request))
            {
                var state = Bool(request, "merged") ? CodeRequestStates.Merged
                    : TextAt(request, "state") == "closed" ? CodeRequestStates.Closed : CodeRequestStates.Open;
                return RequestEvent(repository, Number(request, "number"), TextAt(request, "title"), TextAt(request, "html_url"), TextAt(request, "user", "login"),
                    state, TextAt(request, "head", "ref"), TextAt(request, "base", "ref"), TextAt(request, "created_at"), now);
            }
            return [];
        }

        // ---- GitLab: object_kind "push" / "merge_request" -------------------------------------------

        private static List<CodeEvent> GitLab(JsonElement root, DateTime now)
        {
            var repository = TextAt(root, "project", "path_with_namespace");
            var web = TextAt(root, "project", "web_url") ?? string.Empty;
            if (repository is null)
                return [];
            var kind = TextAt(root, "object_kind");
            if (kind == "push")
            {
                if (Branch(TextAt(root, "ref")) is not string branch)
                    return [];
                var events = new List<CodeEvent> { BranchEvent(repository, branch, $"{web}/-/tree/{branch}", IsZero(TextAt(root, "after")), now) };
                foreach (var commit in Items(root, "commits"))
                    if (CommitEvent(repository, TextAt(commit, "id"), TextAt(commit, "message"), TextAt(commit, "url"), TextAt(commit, "author", "name"),
                        TextAt(commit, "timestamp"), now) is CodeEvent seen)
                        events.Add(seen);
                return events;
            }
            if (kind == "merge_request" && root.TryGetProperty("object_attributes", out var request))
            {
                var state = TextAt(request, "state") switch
                {
                    "merged" => CodeRequestStates.Merged,
                    "closed" => CodeRequestStates.Closed,
                    _ => CodeRequestStates.Open
                };
                return RequestEvent(repository, Number(request, "iid"), TextAt(request, "title"), TextAt(request, "url"), TextAt(root, "user", "name"),
                    state, TextAt(request, "source_branch"), TextAt(request, "target_branch"), TextAt(request, "created_at"), now);
            }
            return [];
        }

        // ---- Azure DevOps: eventType "git.push" / "git.pullrequest.*" -------------------------------

        private static List<CodeEvent> Azure(JsonElement root, DateTime now)
        {
            if (!root.TryGetProperty("resource", out var resource) || resource.ValueKind != JsonValueKind.Object)
                return [];
            var name = TextAt(resource, "repository", "name");
            if (name is null)
                return [];
            var project = TextAt(resource, "repository", "project", "name");
            var repository = project is null ? name : $"{project}/{name}";
            var web = TextAt(resource, "repository", "remoteUrl") ?? string.Empty;
            var type = TextAt(root, "eventType") ?? string.Empty;
            if (type == "git.push")
            {
                var events = new List<CodeEvent>();
                foreach (var update in Items(resource, "refUpdates"))
                    if (Branch(TextAt(update, "name")) is string branch)
                        events.Add(BranchEvent(repository, branch, $"{web}?version=GB{Uri.EscapeDataString(branch)}", IsZero(TextAt(update, "newObjectId")), now));
                foreach (var commit in Items(resource, "commits"))
                {
                    var id = TextAt(commit, "commitId");
                    if (CommitEvent(repository, id, TextAt(commit, "comment"), $"{web}/commit/{id}", TextAt(commit, "author", "name"),
                        TextAt(commit, "author", "date"), now) is CodeEvent seen)
                        events.Add(seen);
                }
                return events;
            }
            if (type.StartsWith("git.pullrequest.", StringComparison.Ordinal))
            {
                var number = Number(resource, "pullRequestId");
                var state = TextAt(resource, "status") switch
                {
                    "completed" => CodeRequestStates.Merged,
                    "abandoned" => CodeRequestStates.Closed,
                    _ => CodeRequestStates.Open
                };
                return RequestEvent(repository, number, TextAt(resource, "title"), $"{web}/pullrequest/{number}", TextAt(resource, "createdBy", "displayName"),
                    state, Branch(TextAt(resource, "sourceRefName")), Branch(TextAt(resource, "targetRefName")), TextAt(resource, "creationDate"), now);
            }
            return [];
        }

        // ---- The events ------------------------------------------------------------------------------

        private static CodeEvent BranchEvent(string repository, string branch, string url, bool gone, DateTime now) =>
            new(CodeItemKinds.Branch, repository, branch, null, url, null, null, null, null, now, gone, branch);

        private static CodeEvent? CommitEvent(string repository, string? id, string? message, string? url, string? author, string? at, DateTime now)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(url))
                return null;
            var words = message ?? string.Empty;
            var firstLine = words.Split('\n', 2)[0].Trim();
            return new(CodeItemKinds.Commit, repository, id, firstLine.Length == 0 ? null : firstLine, url, author, null, null, null, Time(at, now), false, words);
        }

        private static List<CodeEvent> RequestEvent(string repository, string? number, string? title, string? url, string? author, string state,
            string? source, string? target, string? at, DateTime now) =>
            string.IsNullOrWhiteSpace(number) || string.IsNullOrWhiteSpace(url) ? []
                : [new(CodeItemKinds.Request, repository, number, title, url, author, state, source, target, Time(at, now), false, $"{title} {source}")];

        // ---- Reading the JSON ------------------------------------------------------------------------

        // A text at the path; null when it is not there or not a text.
        private static string? TextAt(JsonElement element, params string[] path)
        {
            foreach (var name in path)
                if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out element))
                    return null;
            return element.ValueKind == JsonValueKind.String ? element.GetString() : null;
        }

        private static string? Number(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number)
                ? number.ToString(CultureInfo.InvariantCulture) : null;

        private static bool Bool(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

        private static IEnumerable<JsonElement> Items(JsonElement element, string name) =>
            element.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray() : [];

        // A branch's name from its ref; null for a tag or anything else.
        private static string? Branch(string? reference) =>
            reference is not null && reference.StartsWith(BranchPrefix, StringComparison.Ordinal) && reference.Length > BranchPrefix.Length
                ? reference[BranchPrefix.Length..] : null;

        // The id a host gives a branch that is not there (before it was made, after it was deleted): all zeros.
        private static bool IsZero(string? id) => !string.IsNullOrEmpty(id) && id.All(c => c == '0');

        // A moment as UTC; GitLab writes some as "2026-12-10 09:15:00 UTC". Not readable: now.
        private static DateTime Time(string? text, DateTime now)
        {
            var written = text?.Trim().Replace(" UTC", "Z", StringComparison.Ordinal);
            return DateTime.TryParse(written, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var at)
                ? DateTime.SpecifyKind(at, DateTimeKind.Utc) : now;
        }
    }
}
