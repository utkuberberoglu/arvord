using App.Application.Features.Auth;
using App.Application.Features.Processes;
using App.Repositories;
using CleanApp.API.Extensions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace App.Testing
{
    /// <summary>
    /// The real API, started in the test's own process (user decision 2026-11-03, README decision 12): its own scratch
    /// database on a test server (made by the API at its start, as on a new installation; dropped when the host goes), its
    /// own content root (App_Data: keys, files, the first sign-in link - never the installation's), the given process
    /// code in place of App.Processes, and no timer loop (a test runs the timers itself). Nothing of the product is
    /// replaced; only what lies outside it (the media server, push, the assistant's model) when a test asks for it, and
    /// always the installation report's link to arvord.com.
    /// </summary>
    public sealed partial class ApiHost : WebApplicationFactory<Program>
    {
        public const string AdminEmail = "admin@arvord.test";

        // A fixed password key for test databases only (32 bytes as hex): "tests only, never in a product!!".
        private static readonly string TestPepper = Convert.ToHexString(Encoding.ASCII.GetBytes("tests only, never in a product!!"));

        // One API starts at a time: its settings are also put into this process's environment while it starts (below).
        private static readonly SemaphoreSlim Starting = new(1, 1);

        private readonly string server;
        private readonly string connection;
        private readonly Assembly? processCode;
        private readonly IReadOnlyDictionary<string, string?> settings;
        private readonly SemaphoreSlim adminLock = new(1, 1);
        private Person? admin;

        public string Engine { get; }
        public string Database { get; }
        public string ContentRoot { get; }

        /// <summary>The meetings' media server stand-in (LiveKit is not run by the tests).</summary>
        public FakeMediaServer Media { get; } = new();

        /// <summary>The installation report's link stand-in: a test API never calls arvord.com.</summary>
        public FakeInstallationLink Installations { get; } = new();

        /// <summary>The code editors' stand-in where the designers write code (writesCode): what they would have opened.</summary>
        public FakeCodeEditors Editors { get; } = new();

        /// <summary>As the media relay does when a person's media connection opens with their pass: they are in the meeting.</summary>
        public async Task MediaInAsync(string pass)
        {
            using var scope = Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<App.Application.Features.Meetings.IMeetingService>().JoinedAsync(
                Media.Read(pass) ?? throw new ArgumentException("Not a pass of the test media server.", nameof(pass)));
        }

        /// <summary>As the media relay does when a person's last media connection has closed: they left.</summary>
        public async Task MediaOutAsync(string pass)
        {
            using var scope = Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<App.Application.Features.Meetings.IMeetingService>().LeftAsync(
                Media.Read(pass) ?? throw new ArgumentException("Not a pass of the test media server.", nameof(pass)));
        }

        private ApiHost(string engine, string server, Assembly? processCode, IReadOnlyDictionary<string, string?>? settings, bool writesCode)
        {
            Engine = engine;
            this.server = server;
            this.processCode = processCode;
            Database = ScratchDatabase.NewName();
            connection = ScratchDatabase.ConnectionFor(engine, server, Database);
            ContentRoot = Path.Combine(Path.GetTempPath(), "arvord-tests", Database);
            Directory.CreateDirectory(ContentRoot);
            this.settings = settings ?? new Dictionary<string, string?>();
            if (writesCode)
                Directory.CreateDirectory(ProcessCodeFolder = Path.Combine(ContentRoot, "ProcessCode"));
        }

        /// <summary>
        /// Where the designers write process code, as on a development machine (a host started with writesCode; its own folder
        /// in the content root, empty at the start; the code there is not compiled - the process code is the given assembly);
        /// null: the designers write no code (NoProcessCode), as on a customer's server.
        /// </summary>
        public string? ProcessCodeFolder { get; }

        /// <summary>
        /// Starts an API on a new scratch database of the engine's test server. settings: more or other settings
        /// (e.g. Auth:SignInAttemptsPerMinute for a throttle test); processCode: the process code it runs (null: none);
        /// writesCode: the designers write process code into ProcessCodeFolder (the code writer of a development machine).
        /// </summary>
        public static async Task<ApiHost> StartAsync(string engine, string server, Assembly? processCode,
            IReadOnlyDictionary<string, string?>? settings = null, bool writesCode = false)
        {
            var host = new ApiHost(engine, server, processCode, settings, writesCode);
            await Starting.WaitAsync();
            var before = (Environment.GetEnvironmentVariable("Database__Engine"), Environment.GetEnvironmentVariable("ConnectionStrings__Database"));
            try
            {
                // Also in the environment while the API starts: however the factory hands its settings over, the API cannot
                // read another database's connection (the environment outranks any appsettings.json).
                Environment.SetEnvironmentVariable("Database__Engine", engine);
                Environment.SetEnvironmentVariable("ConnectionStrings__Database", host.connection);
                _ = host.Server; // the API's whole start: the database made and migrated, the first administrator placed
            }
            catch
            {
                await host.DisposeAsync();
                throw;
            }
            finally
            {
                Environment.SetEnvironmentVariable("Database__Engine", before.Item1);
                Environment.SetEnvironmentVariable("ConnectionStrings__Database", before.Item2);
                Starting.Release();
            }
            host.CheckItsOwnPlace();
            return host;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseContentRoot(ContentRoot);
            foreach (var (key, value) in Settings())
                builder.UseSetting(key, value);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ProcessCodeAssembly>();
                services.AddSingleton(new ProcessCodeAssembly(processCode));
                services.RemoveAll<App.Application.Features.Meetings.IMediaServer>();
                services.AddSingleton<App.Application.Features.Meetings.IMediaServer>(Media);
                services.RemoveAll<App.Application.Features.Installation.IInstallationLink>();
                services.AddSingleton<App.Application.Features.Installation.IInstallationLink>(Installations);
                foreach (var timers in services.Where(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(TimerRunner)).ToList())
                    services.Remove(timers);
                if (ProcessCodeFolder is string folder)
                {
                    services.RemoveAll<App.Application.Features.Designer.IProcessCodeWriter>();
                    services.AddSingleton<App.Application.Features.Designer.IProcessCodeWriter>(provider =>
                        new ProcessCodeFileWriter(folder, provider.GetRequiredService<App.Application.Features.Pages.IPageStore>()));
                    services.RemoveAll<App.Application.Features.Designer.ICodeEditors>();
                    services.AddSingleton<App.Application.Features.Designer.ICodeEditors>(Editors);
                }
            });
        }

        private Dictionary<string, string?> Settings()
        {
            var all = new Dictionary<string, string?>
            {
                ["Database:Engine"] = Engine,
                ["ConnectionStrings:Database"] = connection,
                ["Auth:Pepper"] = TestPepper,
                // Every test signs in from the same address: the throttle would count them all as one person.
                ["Auth:SignInAttemptsPerMinute"] = "1000",
                ["Auth:AddressAttemptsPerMinute"] = "100000",
                ["Meetings:Run"] = "false",
                ["Frontend:Path"] = TestServers.FrontEndFolder(),
                ["Logging:LogLevel:Default"] = "Warning",
                ["Logging:LogLevel:Microsoft"] = "Warning",
                ["Logging:LogLevel:Microsoft.EntityFrameworkCore"] = "Warning"
            };
            foreach (var (key, value) in settings)
                all[key] = value;
            return all;
        }

        // The API must run on its scratch database and content root, or the test stops before it writes anything else.
        private void CheckItsOwnPlace()
        {
            using var scope = Services.CreateScope();
            var actual = ScratchDatabase.DatabaseOf(Engine, scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString() ?? string.Empty);
            if (!string.Equals(actual, Database, StringComparison.Ordinal))
                throw new InvalidOperationException($"The test API runs on \"{actual}\", not on its scratch database {Database}; the tests stop.");
            var root = Path.GetFullPath(Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath).TrimEnd(Path.DirectorySeparatorChar);
            if (!string.Equals(root, Path.GetFullPath(ContentRoot).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"The test API's content root is {root}, not its own {ContentRoot}; the tests stop.");
        }

        /// <summary>A way into the API as nobody (the sign-in calls, what needs no sign-in).</summary>
        public Api Anonymous() => new(Client(), null);

        /// <summary>
        /// The first administrator (AdminEmail), made once on the setup page as an installer does - with this start's setup
        /// code - and signed in as an app.
        /// </summary>
        public async Task<Person> Admin()
        {
            await adminLock.WaitAsync();
            try
            {
                if (admin is null)
                {
                    var code = Services.GetRequiredService<SetupCode>().Code
                        ?? throw new InvalidOperationException("The setup page is not open: the scratch database has an administrator already.");
                    var password = "T3st-" + Guid.NewGuid().ToString("N");
                    (await Anonymous().Post<SignInDto>("api/Auth/FirstAdministrator", new FirstAdministratorRequest
                    {
                        Code = SetupCode.Shown(code),
                        FirstName = "Test",
                        LastName = "Admin",
                        Email = AdminEmail,
                        Password = password
                    })).Ok();
                    admin = await SignInAsync(AdminEmail, password);
                }
                return admin;
            }
            finally
            {
                adminLock.Release();
            }
        }

        /// <summary>Opens a sign-in link as its person would: sets a new (test) password with it, then signs in.</summary>
        public async Task<Person> TakeLinkAsync(string link, string email)
        {
            var at = link.IndexOf("token=", StringComparison.Ordinal);
            if (at < 0)
                throw new ArgumentException($"\"{link}\" is not a sign-in link.", nameof(link));
            var token = Uri.UnescapeDataString(link[(at + "token=".Length)..]);
            var password = "T3st-" + Guid.NewGuid().ToString("N");
            (await Anonymous().Post<JsonElement>("api/Auth/Link", new SetPasswordRequest { Token = token, Password = password })).Ok();
            return await SignInAsync(email, password);
        }

        /// <summary>Signs in as an app does (the tokens in the answer) and reads who that is.</summary>
        public async Task<Person> SignInAsync(string email, string password)
        {
            var signed = (await Anonymous().Post<SignInDto>("api/Auth/SignIn", new SignInRequest { Email = email, Password = password, App = true })).Ok();
            // The app's session: its refresh token renews the access token when it runs out (a long test run outlasts it).
            var refresh = signed.RefreshToken;
            async Task<string?> Renew()
            {
                var renewed = await Anonymous().Post<SignInDto>("api/Auth/Refresh", new RefreshRequest { RefreshToken = refresh });
                if (!renewed.IsSuccess || renewed.Data?.AccessToken is not string access)
                    return null;
                refresh = renewed.Data.RefreshToken ?? refresh;
                return access;
            }
            var api = new Api(Client(), signed.AccessToken, Renew);
            var me = (await api.Get<JsonElement>("api/Me")).Ok();
            return new Person(me.GetProperty("userId").GetGuid(), email, me.GetProperty("name").GetString() ?? string.Empty, password, api);
        }

        private HttpClient Client() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        public override async ValueTask DisposeAsync()
        {
            try
            {
                await base.DisposeAsync();
            }
            finally
            {
                ScratchDatabase.Drop(Engine, server, Database);
                try
                {
                    Directory.Delete(ContentRoot, recursive: true);
                }
                catch (IOException)
                {
                    // a file still open (a log): the temp folder goes with the next clean-up of the machine
                }
            }
        }
    }
}
