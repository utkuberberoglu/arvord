using App.Application;
using App.Application.Features.Access;
using App.Application.Features.Auth;
using App.Domain.Options;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// Sign-in in the API (user decision 2026-10-27): every endpoint needs a signed-in person unless it says otherwise
    /// ([AllowAnonymous]: signing in, a password link, a file link, the live and meeting connections with their own
    /// tickets). Who it is comes from the access token (Authorization: Bearer), checked on every request against the
    /// person's current stamp - a removed person or a "sign out everywhere" ends at once.
    /// </summary>
    public static class SignIn
    {
        public const string UseClaim = "bpm:use";

        public static WebApplicationBuilder AddSignIn(this WebApplicationBuilder builder)
        {
            var services = builder.Services;
            services.Configure<AuthOption>(builder.Configuration.GetSection(AuthOption.Key));
            // The server's own keys: tokens, file links, live tickets. In App_Data (backed up with it), not in the user
            // profile; locked to the machine on Windows - losing them only signs everyone out.
            var keys = services.AddDataProtection()
                .SetApplicationName("BPM")
                .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")));
            if (OperatingSystem.IsWindows())
                keys.ProtectKeysWithDpapi(protectToLocalMachine: true);
            services.AddSingleton<AuthKeyFile>();
            services.AddSingleton<IAuthKeys>(provider => provider.GetRequiredService<AuthKeyFile>());
            services.AddSingleton<ISignInTokens, SignInTokens>();
            services.AddSingleton<ISignInThrottle, SignInThrottle>();
            services.AddSingleton(provider => new SetupCode(provider.GetRequiredService<IWebHostEnvironment>().ContentRootPath));
            services.AddSingleton<ISetupGate>(provider => provider.GetRequiredService<SetupCode>());
            services.AddAuthentication(BearerHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, BearerHandler>(BearerHandler.SchemeName, null);
            services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
            services.AddHttpContextAccessor();
            services.AddScoped<ICurrentUser, ClaimsCurrentUser>();
            return builder;
        }

        /// <summary>
        /// At start: the password key (made only before any password exists); while nobody is an administrator, the setup
        /// code (SetupCode) in the log and App_Data/setup-code.txt; and while administrators exist but nobody can sign in,
        /// their sign-in links in the log and App_Data/first-sign-in.txt.
        /// </summary>
        public static WebApplication RunSignInChecks(this WebApplication app)
        {
            var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("SignIn");
            try
            {
                using var scope = app.Services.CreateScope();
                var store = scope.ServiceProvider.GetRequiredService<ISignInStore>();
                app.Services.GetRequiredService<AuthKeyFile>().Load(store.AnyPasswordAsync().GetAwaiter().GetResult());
                var setup = app.Services.GetRequiredService<SetupCode>();
                if (scope.ServiceProvider.GetRequiredService<IFirstAdministrator>().NeededAsync().GetAwaiter().GetResult())
                    setup.Open();
                else
                    setup.Close(); // an administrator is there: no code, and its file goes
            }
            catch (Exception error)
            {
                logger.LogError(error, "Sign-in: the password key could not be loaded. Nobody can sign in.");
                return app;
            }
            // The code's and the links' address is the server's, known once it listens.
            app.Lifetime.ApplicationStarted.Register(() =>
            {
                WriteSetupCode(app, logger);
                WriteFirstLinks(app, logger);
            });
            return app;
        }

        // The server's address (Server:Address); without it the address the API listens on.
        private static string SiteOf(WebApplication app)
        {
            var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
            var given = app.Services.GetRequiredService<IOptions<ServerOption>>().Value.Address;
            return (App.Application.Features.Info.ServerAddress.Check(given).Address
                    ?? addresses.FirstOrDefault(a => a.StartsWith("https://")) ?? addresses.FirstOrDefault() ?? "https://localhost")
                .Replace("://[::]", "://localhost").Replace("://0.0.0.0", "://localhost").Replace("://+", "://localhost").TrimEnd('/');
        }

        private static void WriteSetupCode(WebApplication app, ILogger logger)
        {
            var setup = app.Services.GetRequiredService<SetupCode>();
            if (setup.Code is not string code)
                return;
            try
            {
                var page = $"{SiteOf(app)}/setup.html";
                var shown = SetupCode.Shown(code);
                Directory.CreateDirectory(Path.GetDirectoryName(setup.FilePath)!);
                File.WriteAllLines(setup.FilePath,
                [
                    "Nobody is an administrator yet. Open the setup page and make the first administrator with this code:",
                    $"{page}  -  setup code: {shown}",
                    "A new code is made at each start until the administrator is made; then this file is deleted."
                ]);
                logger.LogWarning("Setup: nobody is an administrator yet. Open {Page} and type the setup code {Code}.", page, shown);
            }
            catch (Exception error)
            {
                logger.LogError(error, "Setup: the setup code could not be written to {File}.", setup.FilePath);
            }
        }

        private static void WriteFirstLinks(WebApplication app, ILogger logger)
        {
            try
            {
                using var scope = app.Services.CreateScope();
                var links = scope.ServiceProvider.GetRequiredService<ISignInAdmin>().FirstSignInLinksAsync().GetAwaiter().GetResult();
                var file = Path.Combine(app.Environment.ContentRootPath, "App_Data", "first-sign-in.txt");
                if (links.Count == 0)
                {
                    if (File.Exists(file))
                        File.Delete(file); // somebody signs in now: the link is not needed (nor left lying around)
                    return;
                }
                var site = SiteOf(app);
                var lines = links.Select(l => $"{l.Email}: {site}/{l.Link} (works until {l.Expires:yyyy-MM-dd HH:mm} UTC)").ToList();
                File.WriteAllLines(file, ["Nobody can sign in yet. Open the link to set the administrator's password:", .. lines]);
                foreach (var line in lines)
                    logger.LogWarning("Sign-in: nobody can sign in yet. Set the administrator's password with this link - {Line}", line);
            }
            catch (Exception error)
            {
                logger.LogError(error, "Sign-in: the first administrator's link could not be made.");
            }
        }
    }

    /// <summary>The access token's person (Authorization: Bearer), if the token is sealed by us, not expired and the stamp is still theirs.</summary>
    public sealed class BearerHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
        ISignInTokens tokens, ISignInStore store) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "Bearer";

        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var header = Request.Headers.Authorization.ToString();
            if (!header.StartsWith(SchemeName + " ", StringComparison.OrdinalIgnoreCase))
                return AuthenticateResult.NoResult();
            var claims = tokens.Read(TokenKind.Access, header[(SchemeName.Length + 1)..]);
            if (claims is null || await store.StampOfActiveAsync(claims.UserId) != claims.Stamp)
                return AuthenticateResult.Fail("The session has ended.");
            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, claims.UserId.ToString()), new Claim(SignIn.UseClaim, claims.Use.ToString())], SchemeName);
            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
        }

        // The usual envelope, so the screens show the message like any other.
        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Response.WriteAsJsonAsync(ServiceResult<object>.Fail(App.Application.Texts.Text.Of("common.signIn"), System.Net.HttpStatusCode.Unauthorized));
        }

        protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return Response.WriteAsJsonAsync(ServiceResult<object>.Fail(App.Application.Texts.Text.Of("api.notAllowed"), System.Net.HttpStatusCode.Forbidden));
        }
    }

    /// <summary>Who is calling: the signed-in person of the request (BearerHandler); null outside a request (the timers).</summary>
    public sealed class ClaimsCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
    {
        public Guid? UserId =>
            Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

        /// <summary>Where the caller's session lives (a refreshed or re-issued token keeps it).</summary>
        public static TokenUse UseOf(ClaimsPrincipal user) =>
            Enum.TryParse<TokenUse>(user.FindFirstValue(SignIn.UseClaim), out var use) ? use : TokenUse.Session;
    }
}
