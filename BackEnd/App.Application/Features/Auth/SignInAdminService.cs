using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Texts;
using App.Domain.Enums;
using System.Net;

namespace App.Application.Features.Auth
{
    /// <summary>
    /// A person's sign-in as an administrator sees it. State: NoPassword (invited, no password yet), Active, Locked (until
    /// LockedUntil) or Stopped (until an administrator unlocks).
    /// </summary>
    public record PersonSignInDto
    {
        public bool HasPassword { get; set; }
        public bool TwoFactor { get; set; }
        public string State { get; set; } = string.Empty;
        public DateTime? LockedUntil { get; set; }
        public DateTime? LastSignIn { get; set; }
    }

    /// <summary>A sign-in link for a person: the page to open (relative to the site), until when it works, whose it is.</summary>
    public record PasswordLinkDto
    {
        public string Link { get; set; } = string.Empty;
        public DateTime Expires { get; set; }
        public string Email { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>They have no password yet (an invitation); otherwise the link replaces their password.</summary>
        public bool IsNew { get; set; }
    }

    /// <summary>One sign-in event in the audit log. Name: the person's today (null: nobody has the e-mail typed).</summary>
    public record SignInEventDto
    {
        public DateTime At { get; set; }
        public Guid? UserId { get; set; }
        public string? Name { get; set; }
        public string Email { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public string? Reason { get; set; }
        public string? Address { get; set; }
        public string? Device { get; set; }
    }

    public interface ISignInAdmin
    {
        Task<ServiceResult<PersonSignInDto>> PersonAsync(Guid userId);
        /// <summary>A link that sets the person's password (an invitation, or a reset); it works for Auth:LinkHours.</summary>
        Task<ServiceResult<PasswordLinkDto>> PasswordLinkAsync(Guid userId);
        Task<ServiceResult<PersonSignInDto>> UnlockAsync(Guid userId, SignInClient client);
        Task<ServiceResult<List<SignInEventDto>>> HistoryAsync(int take, Guid? person);

        /// <summary>When nobody can sign in (a new installation, or before the first password): links for the administrators.</summary>
        Task<List<PasswordLinkDto>> FirstSignInLinksAsync();

        /// <summary>Ends Auth:SignInRetentionDays (the timers): how many events went.</summary>
        Task<int> EndRetentionAsync(DateTime now);
    }

    /// <summary>
    /// The administrator's side of sign-in (user decision 2026-10-27): a person's state, their sign-in link, unlocking, the
    /// sign-in events; and what the installation does by itself - the first administrator's link, the events' retention.
    /// </summary>
    public sealed class SignInAdminService(
        ISignInStore store,
        ISignInTokens tokens,
        IAuthKeys keys,
        IUserRepository userRepository,
        IPermissionResolver permissionResolver,
        Sessions sessions) : ISignInAdmin
    {
        private const string LinkPage = "password.html?token=";

        public async Task<ServiceResult<PersonSignInDto>> PersonAsync(Guid userId)
        {
            var account = await store.GetAsync(userId);
            return account is null
                ? ServiceResult<PersonSignInDto>.Fail(Text.Of("common.personNotFound"), HttpStatusCode.NotFound)
                : ServiceResult<PersonSignInDto>.Success(await StateOfAsync(account));
        }

        public async Task<ServiceResult<PasswordLinkDto>> PasswordLinkAsync(Guid userId)
        {
            var account = await store.GetAsync(userId);
            if (account is null || account.IsDeleted)
                return ServiceResult<PasswordLinkDto>.Fail(Text.Of("common.personNotFound"), HttpStatusCode.NotFound);
            return ServiceResult<PasswordLinkDto>.Success(LinkFor(account));
        }

        public async Task<ServiceResult<PersonSignInDto>> UnlockAsync(Guid userId, SignInClient client)
        {
            var account = await store.GetAsync(userId);
            if (account is null || account.IsDeleted)
                return ServiceResult<PersonSignInDto>.Fail(Text.Of("common.personNotFound"), HttpStatusCode.NotFound);
            await store.RecordAsync(Sessions.Event(SignInKind.Unlocked, account.Id, null, client));
            return ServiceResult<PersonSignInDto>.Success(await StateOfAsync(account));
        }

        public async Task<ServiceResult<List<SignInEventDto>>> HistoryAsync(int take, Guid? person)
        {
            var rows = await store.LatestAsync(Math.Clamp(take, 1, 1000), person);
            return ServiceResult<List<SignInEventDto>>.Success(rows.Select(r => new SignInEventDto
            {
                At = r.At,
                UserId = r.UserId,
                Name = r.Name,
                Email = r.Email,
                Kind = r.Kind.ToString(),
                Reason = r.Reason?.ToString(),
                Address = r.IpAddress,
                Device = r.UserAgent
            }).ToList());
        }

        public async Task<List<PasswordLinkDto>> FirstSignInLinksAsync()
        {
            if (keys.Current is null)
                return [];
            var people = userRepository.Where(u => !u.Isdeleted).ToList();
            var without = (await store.WithoutPasswordAsync()).ToDictionary(a => a.Id);
            if (people.Count == 0 || without.Count < people.Count)
                return []; // somebody has a password: they sign in and give the others their links
            var grants = await permissionResolver.LoadAsync();
            return people.Where(u => grants.Has(u, PermissionCodes.Admin) && without.ContainsKey(u.Id))
                .Select(u => LinkFor(without[u.Id]))
                .ToList();
        }

        public async Task<int> EndRetentionAsync(DateTime now) =>
            sessions.Options.SignInRetentionDays is int days and > 0 ? await store.DeleteOlderThanAsync(now.AddDays(-days)) : 0;

        private PasswordLinkDto LinkFor(SignInAccount account)
        {
            var life = sessions.LinkLife;
            return new PasswordLinkDto
            {
                Link = LinkPage + Uri.EscapeDataString(tokens.Issue(TokenKind.Link, account.Id, account.SecurityStamp, TokenUse.Session, life)),
                Expires = DateTime.UtcNow.Add(life),
                Email = account.Email,
                Name = account.Name,
                IsNew = account.PasswordHash is null
            };
        }

        private async Task<PersonSignInDto> StateOfAsync(SignInAccount account)
        {
            var status = Lockout.Of(await store.SinceLastClearAsync(account.Id), sessions.Options, DateTime.UtcNow);
            return new PersonSignInDto
            {
                HasPassword = account.PasswordHash is not null,
                TwoFactor = account.AuthenticatorKey is not null,
                State = status.State != LockState.Open ? status.State.ToString() : account.PasswordHash is null ? "NoPassword" : "Active",
                LockedUntil = status.Until,
                LastSignIn = await store.LastSignInAsync(account.Id)
            };
        }
    }
}
