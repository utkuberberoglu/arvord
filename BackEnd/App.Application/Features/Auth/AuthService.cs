using App.Application.Features.Access;
using App.Application.Texts;
using App.Domain.Enums;
using System.Net;

namespace App.Application.Features.Auth
{
    /// <summary>Sign in with e-mail and password. Remember: a browser kept signed in; App: a mobile or desktop app (tokens in the answer).</summary>
    public record SignInRequest
    {
        public string? Email { get; set; }
        public string? Password { get; set; }
        public bool Remember { get; set; }
        public bool App { get; set; }
    }

    /// <summary>The two-step code (or a recovery code), with the ticket the password step gave.</summary>
    public record TwoFactorSignInRequest
    {
        public string? Ticket { get; set; }
        public string? Code { get; set; }
    }

    /// <summary>An app's refresh token; a browser sends none (its cookie goes by itself).</summary>
    public record RefreshRequest
    {
        public string? RefreshToken { get; set; }
    }

    public record ChangePasswordRequest
    {
        public string? CurrentPassword { get; set; }
        public string? NewPassword { get; set; }
    }

    /// <summary>The password, set with a link (an invitation or a reset).</summary>
    public record SetPasswordRequest
    {
        public string? Token { get; set; }
        public string? Password { get; set; }
    }

    /// <summary>The person's password again, before a change to their two-step sign-in.</summary>
    public record ConfirmPasswordRequest
    {
        public string? Password { get; set; }
    }

    /// <summary>Turns two-step sign-in on: the key the setup gave, a code the app shows for it, and the password.</summary>
    public record EnableTwoFactorRequest
    {
        public string? Key { get; set; }
        public string? Code { get; set; }
        public string? Password { get; set; }
    }

    /// <summary>Whose a password link is. IsNew: they have no password yet (an invitation), otherwise a reset.</summary>
    public record PasswordLinkInfoDto
    {
        public string Email { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsNew { get; set; }
        public int MinLength { get; set; }
    }

    public record TwoFactorStateDto
    {
        public bool IsOn { get; set; }
        public int RecoveryCodesLeft { get; set; }
    }

    /// <summary>
    /// A key to set up an authenticator app with: typed (Key), scanned (QrCode, an image link) or, on the phone that has
    /// the authenticator, opened (AppLink, the otpauth:// link the QR code carries).
    /// </summary>
    public record TwoFactorSetupDto
    {
        public string Key { get; set; } = string.Empty;
        public string QrCode { get; set; } = string.Empty;
        public string AppLink { get; set; } = string.Empty;
    }

    /// <summary>New recovery codes, shown once. Session: this session's new tokens when the change ended the others.</summary>
    public record RecoveryCodesDto
    {
        public List<string> Codes { get; set; } = new();
        public SignInDto? Session { get; set; }
    }

    public interface IAuthService
    {
        Task<ServiceResult<SignInDto>> SignInAsync(SignInRequest request, SignInClient client);
        Task<ServiceResult<SignInDto>> TwoFactorAsync(TwoFactorSignInRequest request, SignInClient client);
        Task<ServiceResult<SignInDto>> RefreshAsync(string? refreshToken);
        /// <summary>Records the sign-out of the refresh token's person (the token itself is forgotten by the caller).</summary>
        Task<ServiceResult> SignOutAsync(string? refreshToken, SignInClient client);
        /// <summary>Ends every session of the caller, on every device, this one too.</summary>
        Task<ServiceResult> SignOutEverywhereAsync(SignInClient client);
        /// <summary>A new password; the caller's other sessions end, this one goes on with the tokens returned.</summary>
        Task<ServiceResult<SignInDto>> ChangePasswordAsync(TokenUse use, ChangePasswordRequest request, SignInClient client);
        Task<ServiceResult<PasswordLinkInfoDto>> LinkAsync(string? token);
        /// <summary>Sets the password with a link; the person then signs in with it.</summary>
        Task<ServiceResult<PasswordLinkInfoDto>> SetPasswordAsync(SetPasswordRequest request, SignInClient client);
        Task<ServiceResult<TwoFactorStateDto>> TwoFactorStateAsync();
        Task<ServiceResult<TwoFactorSetupDto>> TwoFactorSetupAsync();
        Task<ServiceResult<RecoveryCodesDto>> EnableTwoFactorAsync(TokenUse use, EnableTwoFactorRequest request, SignInClient client);
        Task<ServiceResult<SignInDto>> DisableTwoFactorAsync(TokenUse use, ConfirmPasswordRequest request, SignInClient client);
        Task<ServiceResult<RecoveryCodesDto>> NewRecoveryCodesAsync(ConfirmPasswordRequest request, SignInClient client);
        /// <summary>A new installation's first administrator, made with the setup code and signed in (FirstAdministrator.cs).</summary>
        Task<ServiceResult<SignInDto>> FirstAdministratorAsync(FirstAdministratorRequest request, SignInClient client);
    }

    /// <summary>
    /// A person's own sign-in (user decision 2026-10-27): e-mail + password, the optional two-step code, sessions that
    /// refresh, sign-out, their password and their two-step sign-in. Messages go to the screen as they are. A refused
    /// attempt says the same whether the e-mail exists or the password is wrong; a lockout says so (like Identity).
    /// </summary>
    public sealed class AuthService(
        ICurrentUser currentUser,
        ISignInStore store,
        IPasswords passwords,
        ITwoFactor twoFactor,
        ISignInTokens tokens,
        ISignInThrottle throttle,
        IAuthKeys keys,
        Sessions sessions,
        ISetupGate setup,
        IFirstAdministrator firstAdministrator) : IAuthService
    {
        private static string WrongMessage => Text.Of("auth.wrongEmailOrPassword");
        private static string TooManyMessage => Text.Of("auth.tooManyAttempts");
        private static string SignInAgain => Text.Of("auth.sessionEnded");
        private static readonly TimeSpan TicketLife = TimeSpan.FromMinutes(5);

        public async Task<ServiceResult<SignInDto>> SignInAsync(SignInRequest request, SignInClient client)
        {
            var email = request.Email?.Trim() ?? string.Empty;
            var password = request.Password ?? string.Empty;
            if (email.Length == 0 || password.Length == 0)
                return ServiceResult<SignInDto>.Fail(Text.Of("auth.enterEmailAndPassword"));
            if (!throttle.TryTake(client.Address, email.ToUpperInvariant()))
                return ServiceResult<SignInDto>.Fail(TooManyMessage, HttpStatusCode.TooManyRequests);
            if (keys.Current is null)
                return KeyMissing<SignInDto>();

            var account = await store.FindAsync(email);
            if (account is null || account.IsDeleted)
            {
                passwords.Verify(null, password); // the same time as a real check
                await store.RecordAsync(account is null
                    ? Sessions.Event(SignInKind.Failed, null, email, client, SignInFailure.UnknownEmail)
                    : Sessions.Event(SignInKind.Failed, account.Id, null, client, SignInFailure.Removed));
                return ServiceResult<SignInDto>.Fail(WrongMessage, HttpStatusCode.Unauthorized);
            }
            if (await RefusedAsync(account, client) is { } refused)
                return ServiceResult<SignInDto>.Fail(refused, HttpStatusCode.Unauthorized);
            if (account.PasswordHash is null)
            {
                passwords.Verify(null, password);
                await store.RecordAsync(Sessions.Event(SignInKind.Failed, account.Id, null, client, SignInFailure.NoPassword));
                return ServiceResult<SignInDto>.Fail(Text.Of("auth.noPasswordYet"), HttpStatusCode.Unauthorized);
            }

            var check = passwords.Verify(account.PasswordHash, password);
            if (check == PasswordCheck.Wrong)
                return ServiceResult<SignInDto>.Fail(await WrongAsync(account, SignInKind.Failed, client) ?? WrongMessage, HttpStatusCode.Unauthorized);
            var use = request.App ? TokenUse.App : request.Remember ? TokenUse.Remember : TokenUse.Session;
            var rehash = check == PasswordCheck.RightButOld ? new AccountChange(PasswordHash: passwords.Hash(password)) : null;

            if (account.AuthenticatorKey is not null)
            {
                // The password was right; the session opens after the code. A newer hash is kept already (no event:
                // it is the same password).
                if (rehash is not null)
                    await store.ChangeAsync(account.Id, rehash, null);
                return ServiceResult<SignInDto>.Success(new SignInDto
                {
                    NeedsCode = true,
                    Ticket = tokens.Issue(TokenKind.TwoFactor, account.Id, account.SecurityStamp, use, TicketLife)
                });
            }
            var signedIn = Sessions.Event(SignInKind.SignedIn, account.Id, null, client);
            if (rehash is null)
                await store.RecordAsync(signedIn);
            else
                await store.ChangeAsync(account.Id, rehash, signedIn);
            return ServiceResult<SignInDto>.Success(sessions.Open(account.Id, account.SecurityStamp, use));
        }

        public async Task<ServiceResult<SignInDto>> TwoFactorAsync(TwoFactorSignInRequest request, SignInClient client)
        {
            var ticket = tokens.Read(TokenKind.TwoFactor, request.Ticket);
            if (ticket is null)
                return ServiceResult<SignInDto>.Fail(Text.Of("auth.tookTooLong"), HttpStatusCode.Unauthorized);
            if (!throttle.TryTake(client.Address, ticket.UserId.ToString()))
                return ServiceResult<SignInDto>.Fail(TooManyMessage, HttpStatusCode.TooManyRequests);
            if (keys.Current is null)
                return KeyMissing<SignInDto>();
            var account = await store.GetAsync(ticket.UserId);
            if (account is null || account.IsDeleted || account.SecurityStamp != ticket.Stamp || account.AuthenticatorKey is null)
                return ServiceResult<SignInDto>.Fail(Text.Of("auth.tookTooLong"), HttpStatusCode.Unauthorized);
            if (await RefusedAsync(account, client) is { } refused)
                return ServiceResult<SignInDto>.Fail(refused, HttpStatusCode.Unauthorized);

            // Six digits: the app's code; letters: a recovery code, used up.
            var code = request.Code?.Trim() ?? string.Empty;
            AccountChange? change = null;
            bool right;
            if (code.Any(char.IsLetter))
            {
                right = twoFactor.TryUseRecoveryCode(account.RecoveryCodes, code, out var left);
                if (right)
                    change = new AccountChange(TwoFactor: new TwoFactorSecrets(account.AuthenticatorKey, left));
            }
            else
                right = twoFactor.Open(account.AuthenticatorKey) is { } key && twoFactor.Checks(key, code, DateTime.UtcNow);
            if (!right)
                return ServiceResult<SignInDto>.Fail(await WrongAsync(account, SignInKind.TwoFactorFailed, client) ?? Text.Of("auth.codeNotRight"), HttpStatusCode.Unauthorized);
            var signedIn = Sessions.Event(SignInKind.SignedIn, account.Id, null, client);
            if (change is null)
                await store.RecordAsync(signedIn);
            else
                await store.ChangeAsync(account.Id, change, signedIn);
            return ServiceResult<SignInDto>.Success(sessions.Open(account.Id, account.SecurityStamp, ticket.Use));
        }

        public async Task<ServiceResult<SignInDto>> RefreshAsync(string? refreshToken)
        {
            var claims = tokens.Read(TokenKind.Refresh, refreshToken);
            if (claims is null || await store.StampOfActiveAsync(claims.UserId) != claims.Stamp)
                return ServiceResult<SignInDto>.Fail(SignInAgain, HttpStatusCode.Unauthorized);
            return ServiceResult<SignInDto>.Success(sessions.Open(claims.UserId, claims.Stamp, claims.Use));
        }

        public async Task<ServiceResult> SignOutAsync(string? refreshToken, SignInClient client)
        {
            var who = tokens.Read(TokenKind.Refresh, refreshToken)?.UserId ?? currentUser.UserId;
            if (who is Guid id && await store.GetAsync(id) is not null)
                await store.RecordAsync(Sessions.Event(SignInKind.SignedOut, id, null, client));
            return ServiceResult.Success();
        }

        public async Task<ServiceResult> SignOutEverywhereAsync(SignInClient client)
        {
            if (await MeAsync() is not { } account)
                return ServiceResult.Fail(SignInAgain, HttpStatusCode.Unauthorized);
            await store.ChangeAsync(account.Id, new AccountChange(SecurityStamp: NewStamp()),
                Sessions.Event(SignInKind.SignedOutEverywhere, account.Id, null, client));
            return ServiceResult.Success();
        }

        public async Task<ServiceResult<SignInDto>> ChangePasswordAsync(TokenUse use, ChangePasswordRequest request, SignInClient client)
        {
            if (await MeAsync() is not { } account)
                return ServiceResult<SignInDto>.Fail(SignInAgain, HttpStatusCode.Unauthorized);
            if (await ConfirmAsync(account, request.CurrentPassword, client) is { } wrong)
                return ServiceResult<SignInDto>.Fail(wrong);
            var password = request.NewPassword ?? string.Empty;
            if (passwords.ProblemOf(password, account.Email) is { } problem)
                return ServiceResult<SignInDto>.Fail(problem);
            var stamp = NewStamp();
            await store.ChangeAsync(account.Id, new AccountChange(PasswordHash: passwords.Hash(password), SecurityStamp: stamp),
                Sessions.Event(SignInKind.PasswordChanged, account.Id, null, client));
            return ServiceResult<SignInDto>.Success(sessions.Open(account.Id, stamp, use));
        }

        public async Task<ServiceResult<PasswordLinkInfoDto>> LinkAsync(string? token)
        {
            var account = await LinkedAsync(token);
            return account is null ? LinkGone() : ServiceResult<PasswordLinkInfoDto>.Success(InfoOf(account));
        }

        public async Task<ServiceResult<PasswordLinkInfoDto>> SetPasswordAsync(SetPasswordRequest request, SignInClient client)
        {
            if (!throttle.TryTake(client.Address, "link"))
                return ServiceResult<PasswordLinkInfoDto>.Fail(TooManyMessage, HttpStatusCode.TooManyRequests);
            if (keys.Current is null)
                return KeyMissing<PasswordLinkInfoDto>();
            var account = await LinkedAsync(request.Token);
            if (account is null)
                return LinkGone();
            var password = request.Password ?? string.Empty;
            if (passwords.ProblemOf(password, account.Email) is { } problem)
                return ServiceResult<PasswordLinkInfoDto>.Fail(problem);
            // A new stamp: this link, any other one and every session end with it.
            await store.ChangeAsync(account.Id, new AccountChange(PasswordHash: passwords.Hash(password), SecurityStamp: NewStamp()),
                Sessions.Event(account.PasswordHash is null ? SignInKind.PasswordSet : SignInKind.PasswordReset, account.Id, null, client));
            return ServiceResult<PasswordLinkInfoDto>.Success(InfoOf(account));
        }

        public async Task<ServiceResult<TwoFactorStateDto>> TwoFactorStateAsync()
        {
            if (await MeAsync() is not { } account)
                return ServiceResult<TwoFactorStateDto>.Fail(SignInAgain, HttpStatusCode.Unauthorized);
            return ServiceResult<TwoFactorStateDto>.Success(new TwoFactorStateDto
            {
                IsOn = account.AuthenticatorKey is not null,
                RecoveryCodesLeft = twoFactor.RecoveryCodesLeft(account.RecoveryCodes)
            });
        }

        public async Task<ServiceResult<TwoFactorSetupDto>> TwoFactorSetupAsync()
        {
            if (await MeAsync() is not { } account)
                return ServiceResult<TwoFactorSetupDto>.Fail(SignInAgain, HttpStatusCode.Unauthorized);
            var key = twoFactor.NewKey();
            var link = twoFactor.AppLink(key, account.Email);
            return ServiceResult<TwoFactorSetupDto>.Success(new TwoFactorSetupDto
            {
                Key = key,
                QrCode = QrCode.SvgDataLink(link),
                AppLink = link
            });
        }

        public async Task<ServiceResult<RecoveryCodesDto>> EnableTwoFactorAsync(TokenUse use, EnableTwoFactorRequest request, SignInClient client)
        {
            if (await MeAsync() is not { } account)
                return ServiceResult<RecoveryCodesDto>.Fail(SignInAgain, HttpStatusCode.Unauthorized);
            if (account.AuthenticatorKey is not null)
                return ServiceResult<RecoveryCodesDto>.Fail(Text.Of("auth.twoStepAlreadyOn"));
            if (await ConfirmAsync(account, request.Password, client) is { } wrong)
                return ServiceResult<RecoveryCodesDto>.Fail(wrong);
            var key = request.Key ?? string.Empty;
            if (!twoFactor.Checks(key, request.Code ?? string.Empty, DateTime.UtcNow))
                return ServiceResult<RecoveryCodesDto>.Fail(Text.Of("auth.codeNotRightNow"));
            var (codes, stored) = twoFactor.NewRecoveryCodes();
            var stamp = NewStamp();
            await store.ChangeAsync(account.Id, new AccountChange(SecurityStamp: stamp, TwoFactor: new TwoFactorSecrets(twoFactor.Seal(key), stored)),
                Sessions.Event(SignInKind.TwoFactorChanged, account.Id, null, client));
            return ServiceResult<RecoveryCodesDto>.Success(new RecoveryCodesDto { Codes = codes, Session = sessions.Open(account.Id, stamp, use) });
        }

        public async Task<ServiceResult<SignInDto>> DisableTwoFactorAsync(TokenUse use, ConfirmPasswordRequest request, SignInClient client)
        {
            if (await MeAsync() is not { } account)
                return ServiceResult<SignInDto>.Fail(SignInAgain, HttpStatusCode.Unauthorized);
            if (account.AuthenticatorKey is null)
                return ServiceResult<SignInDto>.Fail(Text.Of("auth.twoStepAlreadyOff"));
            if (await ConfirmAsync(account, request.Password, client) is { } wrong)
                return ServiceResult<SignInDto>.Fail(wrong);
            var stamp = NewStamp();
            await store.ChangeAsync(account.Id, new AccountChange(SecurityStamp: stamp, TwoFactor: new TwoFactorSecrets(null, null)),
                Sessions.Event(SignInKind.TwoFactorChanged, account.Id, null, client));
            return ServiceResult<SignInDto>.Success(sessions.Open(account.Id, stamp, use));
        }

        public async Task<ServiceResult<RecoveryCodesDto>> NewRecoveryCodesAsync(ConfirmPasswordRequest request, SignInClient client)
        {
            if (await MeAsync() is not { } account)
                return ServiceResult<RecoveryCodesDto>.Fail(SignInAgain, HttpStatusCode.Unauthorized);
            if (account.AuthenticatorKey is null)
                return ServiceResult<RecoveryCodesDto>.Fail(Text.Of("auth.turnOnTwoStepFirst"));
            if (await ConfirmAsync(account, request.Password, client) is { } wrong)
                return ServiceResult<RecoveryCodesDto>.Fail(wrong);
            var (codes, stored) = twoFactor.NewRecoveryCodes();
            await store.ChangeAsync(account.Id, new AccountChange(TwoFactor: new TwoFactorSecrets(account.AuthenticatorKey, stored)),
                Sessions.Event(SignInKind.TwoFactorChanged, account.Id, null, client));
            return ServiceResult<RecoveryCodesDto>.Success(new RecoveryCodesDto { Codes = codes });
        }

        // ---- shared -------------------------------------------------------------------------------

        private async Task<SignInAccount?> MeAsync() =>
            currentUser.UserId is Guid id && await store.GetAsync(id) is { IsDeleted: false } account ? account : null;

        // A locked or stopped person is refused before their password is even looked at (the attempt is recorded).
        private async Task<string?> RefusedAsync(SignInAccount account, SignInClient client)
        {
            var status = Lockout.Of(await store.SinceLastClearAsync(account.Id), sessions.Options, DateTime.UtcNow);
            if (status.State == LockState.Open)
                return null;
            await store.RecordAsync(Sessions.Event(SignInKind.Failed, account.Id, null, client, SignInFailure.TooMany));
            return MessageOf(status);
        }

        // A wrong password or code: recorded, and perhaps the lockout it brings; its message (null: just wrong).
        private async Task<string?> WrongAsync(SignInAccount account, SignInKind kind, SignInClient client)
        {
            await store.RecordAsync(Sessions.Event(kind, account.Id, null, client, kind == SignInKind.Failed ? SignInFailure.WrongPassword : null));
            var events = await store.SinceLastClearAsync(account.Id);
            if (Lockout.After(events, sessions.Options) is not { } locks)
                return null;
            await store.RecordAsync(Sessions.Event(locks, account.Id, null, client));
            return MessageOf(locks == SignInKind.Stopped
                ? new LockStatus(LockState.Stopped, null)
                : new LockStatus(LockState.Locked, DateTime.UtcNow.AddMinutes(Lockout.Minutes(sessions.Options))));
        }

        // The signed-in person's password again (a change to their sign-in): wrong ones count towards a lockout.
        private async Task<string?> ConfirmAsync(SignInAccount account, string? password, SignInClient client)
        {
            if (!throttle.TryTake(client.Address, account.Id.ToString()))
                return TooManyMessage;
            if (await RefusedAsync(account, client) is { } refused)
                return refused;
            if (passwords.Verify(account.PasswordHash, password ?? string.Empty) != PasswordCheck.Wrong)
                return null;
            return await WrongAsync(account, SignInKind.Failed, client) ?? Text.Of("auth.passwordNotRight");
        }

        private static string MessageOf(LockStatus status) => status.State == LockState.Stopped
            ? Text.Of("auth.accountStopped")
            : Text.Of("auth.tryAgainIn", new { minutes = Math.Max(1, (int)Math.Ceiling((status.Until!.Value - DateTime.UtcNow).TotalMinutes)) });

        private async Task<SignInAccount?> LinkedAsync(string? token)
        {
            var claims = tokens.Read(TokenKind.Link, token);
            if (claims is null)
                return null;
            var account = await store.GetAsync(claims.UserId);
            return account is { IsDeleted: false } && account.SecurityStamp == claims.Stamp ? account : null;
        }

        public async Task<ServiceResult<SignInDto>> FirstAdministratorAsync(FirstAdministratorRequest request, SignInClient client)
        {
            if (!setup.IsOpen)
                return ServiceResult<SignInDto>.Fail(Text.Of("auth.administratorThere"), HttpStatusCode.Conflict);
            if (!throttle.TryTake(client.Address, "setup"))
                return ServiceResult<SignInDto>.Fail(TooManyMessage, HttpStatusCode.TooManyRequests);
            if (!setup.Matches(request.Code))
                return ServiceResult<SignInDto>.Fail(Text.Of("auth.setupCodeNotRight"));
            if (keys.Current is null)
                return KeyMissing<SignInDto>();
            var email = request.Email!.Trim();
            var password = request.Password ?? string.Empty;
            if (passwords.ProblemOf(password, email) is { } problem)
                return ServiceResult<SignInDto>.Fail(problem);

            var stamp = NewStamp();
            var placed = await firstAdministrator.PlaceAsync(
                new NewAdministrator(email, request.FirstName!.Trim(), request.LastName!.Trim(), passwords.Hash(password), stamp));
            setup.Close(); // placed now, or by someone else meanwhile: either way setup is done
            if (placed is not Guid id)
                return ServiceResult<SignInDto>.Fail(Text.Of("auth.administratorThere"), HttpStatusCode.Conflict);
            await store.RecordAsync(Sessions.Event(SignInKind.PasswordSet, id, null, client));
            return ServiceResult<SignInDto>.Success(sessions.Open(id, stamp, TokenUse.Session));
        }

        private PasswordLinkInfoDto InfoOf(SignInAccount account) => new()
        {
            Email = account.Email,
            Name = account.Name,
            IsNew = account.PasswordHash is null,
            MinLength = passwords.MinLength
        };

        private static ServiceResult<PasswordLinkInfoDto> LinkGone() =>
            ServiceResult<PasswordLinkInfoDto>.Fail(Text.Of("auth.linkGone"), HttpStatusCode.Gone);

        private static ServiceResult<T> KeyMissing<T>() =>
            ServiceResult<T>.Fail(Text.Of("auth.keyMissing"),
                HttpStatusCode.ServiceUnavailable);

        private static string NewStamp() => App.Domain.Entities.User.NewSecurityStamp();
    }
}
