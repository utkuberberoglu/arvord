using App.Application.Contracts.Persistence;
using App.Application.Features.Info;
using App.Application.Features.Processes;
using App.Application.Features.Projects;
using App.Application.Texts;
using App.Domain.Entities;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Net;
using System.Security.Cryptography;

namespace App.Application.Features.CodeHosts
{
    /// <summary>
    /// The company's code host on Company settings: which one (Kind; null: none), the address its hooks are sent to (the server's one
    /// address + HookPath; AddressProblem when Server:Address is not right yet), the secret it signs them with, and for Azure DevOps
    /// the header that carries it.
    /// </summary>
    public record CodeHostDto
    {
        public string? Kind { get; set; }
        public List<string> Kinds { get; set; } = [];
        public string? HookAddress { get; set; }
        public string? AddressProblem { get; set; }
        public string? Secret { get; set; }
        public string? SecretProblem { get; set; }
        public string SecretHeader { get; set; } = CodeHostHooks.AzureSecretHeader;
    }

    public record SaveCodeHostRequest(string? Kind);

    /// <summary>What a hook changed: the commits, branches and requests written, and the tickets they name.</summary>
    public record CodeHookDto
    {
        public int Items { get; set; }
        public int Tickets { get; set; }
    }

    /// <summary>The hooks' secret kept protected in the database (WebApp.API: Data Protection, its keys in App_Data/keys).</summary>
    public interface ICodeHostSecrets
    {
        string Protect(string secret);

        /// <summary>The secret; null when this server's keys cannot read it (App_Data lost or replaced).</summary>
        string? Unprotect(string protectedSecret);
    }

    public interface ICodeHostService
    {
        Task<CodeHostDto> SettingsAsync();

        /// <summary>Chooses the code host (null or empty: none - its secret goes too); a secret is made the first time.</summary>
        Task<ServiceResult<CodeHostDto>> SaveAsync(SaveCodeHostRequest request);

        /// <summary>A new secret: the code host must be given it again.</summary>
        Task<ServiceResult<CodeHostDto>> NewSecretAsync();

        /// <summary>A hook from the code host (anonymous: its signature is the check). Its body is read only while a code host is chosen.</summary>
        Task<ServiceResult<CodeHookDto>> ReceiveAsync(IReadOnlyDictionary<string, string> headers, Func<Task<byte[]>> readBody);
    }

    /// <summary>
    /// The code host (owner, 2026-12-10, README "To do" 6 G: GitHub, GitLab or Azure DevOps - the company's administrator chooses and
    /// sets up one). The way in is the host's hooks (no reading of the host, nothing asked of it again and again): it sends every push
    /// and pull / merge request to api/CodeHost/Hook, signed with a secret the server made (CompanySetting.Codehostsecret, protected).
    /// A commit, branch or request is written only when it names a ticket by its key (TicketKeys.In, IProjectAccess.FindTicket - old keys
    /// too) or is written already (a request's later state); a branch deleted on the host goes with its links; links are only added.
    /// One hook at a time (a lock), one save.
    /// </summary>
    public sealed class CodeHostService(
        IGenericRepository<CompanySetting> settingsRepository,
        IGenericRepository<CodeItem> itemRepository,
        IGenericRepository<ProjectTicketCodeItem> linkRepository,
        IProjectAccess projectAccess,
        ICodeHostSecrets secrets,
        IOptions<ServerOption> server,
        IProcessDataStore dataStore,
        IAppLocks locks,
        IUnitOfWork unitOfWork) : ICodeHostService
    {
        /// <summary>Where the hooks are sent, under the server's one address.</summary>
        public const string HookPath = "api/CodeHost/Hook";
        private const string Lock = "code-host";

        public async Task<CodeHostDto> SettingsAsync() => Dto(await settingsRepository.GetByIdAsync(CompanySetting.CompanyId));

        public async Task<ServiceResult<CodeHostDto>> SaveAsync(SaveCodeHostRequest request)
        {
            var kind = string.IsNullOrWhiteSpace(request.Kind) ? null : CodeHostKinds.All.FirstOrDefault(k => k == request.Kind.Trim());
            if (!string.IsNullOrWhiteSpace(request.Kind) && kind is null)
                return ServiceResult<CodeHostDto>.Fail(Text.Of("codeHost.chooseKind"));
            var row = await settingsRepository.GetByIdAsync(CompanySetting.CompanyId);
            if (row is null)
                return ServiceResult<CodeHostDto>.Fail(Text.Of("common.settingsNotMade"), HttpStatusCode.Conflict);
            row.Codehostkind = kind;
            row.Codehostsecret = kind is null ? null : row.Codehostsecret ?? secrets.Protect(NewSecret());
            settingsRepository.Update(row);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<CodeHostDto>.Success(Dto(row));
        }

        public async Task<ServiceResult<CodeHostDto>> NewSecretAsync()
        {
            var row = await settingsRepository.GetByIdAsync(CompanySetting.CompanyId);
            if (row?.Codehostkind is null)
                return ServiceResult<CodeHostDto>.Fail(Text.Of("codeHost.off"), HttpStatusCode.Conflict);
            row.Codehostsecret = secrets.Protect(NewSecret());
            settingsRepository.Update(row);
            await unitOfWork.SaveChangesAsync();
            return ServiceResult<CodeHostDto>.Success(Dto(row));
        }

        public async Task<ServiceResult<CodeHookDto>> ReceiveAsync(IReadOnlyDictionary<string, string> headers, Func<Task<byte[]>> readBody)
        {
            var row = await settingsRepository.GetByIdAsync(CompanySetting.CompanyId);
            if (row?.Codehostkind is not string kind || row.Codehostsecret is null)
                return ServiceResult<CodeHookDto>.Fail(Text.Of("codeHost.off"), HttpStatusCode.NotFound);
            var hook = new CodeHostHook(headers, await readBody());
            if (secrets.Unprotect(row.Codehostsecret) is not string secret || !CodeHostHooks.IsSigned(kind, secret, hook))
                return ServiceResult<CodeHookDto>.Fail(Text.Of("codeHost.notSigned"), HttpStatusCode.Unauthorized);
            var now = DateTime.UtcNow;
            var (events, problem) = CodeHostHooks.Read(kind, hook, now);
            if (problem is not null)
                return ServiceResult<CodeHookDto>.Fail(problem);

            await using var transaction = await dataStore.BeginAsync();
            await locks.TakeAsync(Lock);
            var tickets = new Dictionary<string, Guid?>();
            Guid? TicketOf(string key)
            {
                if (!tickets.TryGetValue(key, out var id))
                    tickets[key] = id = projectAccess.FindTicket(key)?.Ticket.Id;
                return id;
            }
            // The rows of this hook: an item met twice (a commit pushed to two branches in one push) is written once. Fresh: added by it.
            var met = new Dictionary<(string Kind, string Repository, string Ref), (CodeItem Item, HashSet<Guid> Linked, bool Fresh)?>();
            var written = 0;
            var named = new HashSet<Guid>();
            foreach (var seen in events)
            {
                var repository = Cut(seen.Repository, 300)!;
                var reference = Cut(seen.Ref, 300)!;
                var key = (seen.Kind, repository, reference);
                if (!met.TryGetValue(key, out var known))
                {
                    var stored = itemRepository.Where(i => i.Kind == seen.Kind && i.Repository == repository && i.Ref == reference).FirstOrDefault();
                    known = stored is null ? null : (stored, linkRepository.Where(l => l.Codeitemid == stored.Id).Select(l => l.Projectticketid).ToHashSet(), false);
                    met[key] = known;
                }
                if (seen.Gone)
                {
                    if (known is { Fresh: false } gone)
                    {
                        foreach (var link in linkRepository.Where(l => l.Codeitemid == gone.Item.Id).ToList())
                            linkRepository.Delete(link);
                        itemRepository.Delete(gone.Item);
                        met[key] = null;
                        written++;
                    }
                    continue;
                }
                var ticketIds = TicketKeys.In(seen.Words).Select(TicketOf).OfType<Guid>().Distinct().ToList();
                if (known is not { } entry)
                {
                    if (ticketIds.Count == 0)
                        continue;
                    var item = new CodeItem { Id = Guid.NewGuid(), Kind = seen.Kind, Repository = repository, Ref = reference, Createdat = now };
                    Fill(item, seen);
                    await itemRepository.AddAsync(item);
                    entry = (item, [], true);
                    met[key] = entry;
                    written++;
                }
                else if (seen.Kind == CodeItemKinds.Request && Changed(entry.Item, seen))
                {
                    Fill(entry.Item, seen);
                    itemRepository.Update(entry.Item);
                    written++;
                }
                foreach (var ticketId in ticketIds.Where(entry.Linked.Add))
                    await linkRepository.AddAsync(new ProjectTicketCodeItem { Projectticketid = ticketId, Codeitemid = entry.Item.Id, Createdat = now });
                named.UnionWith(ticketIds);
            }
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
            return ServiceResult<CodeHookDto>.Success(new CodeHookDto { Items = written, Tickets = named.Count });
        }

        // An item's values from what the host told (a request's change them; a commit's and a branch's never change).
        private static void Fill(CodeItem item, CodeEvent seen)
        {
            item.Title = Cut(seen.Title, 500);
            item.Url = Cut(seen.Url, 1000)!;
            item.Author = Cut(seen.Author, 200);
            item.State = seen.State;
            item.Sourcebranch = Cut(seen.SourceBranch, 300);
            item.Targetbranch = Cut(seen.TargetBranch, 300);
            item.At = seen.At;
        }

        private static bool Changed(CodeItem item, CodeEvent seen) =>
            item.Title != Cut(seen.Title, 500) || item.State != seen.State || item.Url != Cut(seen.Url, 1000)
            || item.Sourcebranch != Cut(seen.SourceBranch, 300) || item.Targetbranch != Cut(seen.TargetBranch, 300);

        private static string? Cut(string? text, int most) => text is null ? null : text.Length <= most ? text : text[..most];

        // 32 random bytes, as letters and digits a host's settings take.
        private static string NewSecret() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

        private CodeHostDto Dto(CompanySetting? row)
        {
            var (address, addressProblem) = ServerAddress.Check(server.Value.Address);
            var dto = new CodeHostDto { Kind = row?.Codehostkind, Kinds = [.. CodeHostKinds.All] };
            if (row?.Codehostkind is null)
                return dto;
            dto.HookAddress = address is null ? null : $"{address.TrimEnd('/')}/{HookPath}";
            dto.AddressProblem = addressProblem;
            dto.Secret = row.Codehostsecret is null ? null : secrets.Unprotect(row.Codehostsecret);
            dto.SecretProblem = dto.Secret is null ? Text.Of("codeHost.secretLost") : null;
            return dto;
        }
    }
}
