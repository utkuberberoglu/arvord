using App.Application.Features.Processes;
using App.Application.Features.Access;
using App.Application.Features.Designer;
using App.Application.Features.Pages;
using App.Processes;
using App.Persistence.Extensions;
using App.Services.Extensions;
using CleanApp.API.ExceptionHandlers;
using CleanApp.API.Extensions;
using CleanApp.API.Filters;

var builder = WebApplication.CreateBuilder(args);

// An invalid request (a validator's rule, a value that does not bind) is answered by FluentValidationFilter in the
// ServiceResult envelope (errorMessage), as every other refusal - [ApiController]'s own filter, which answered first with
// ASP.NET's ProblemDetails, is switched off (2026-11-15: the pages read only the envelope and showed the raw answer).
builder.Services.AddControllers(options =>
    {
        options.Filters.Add<FluentValidationFilter>();
        BindingMessages.Use(options.ModelBindingMessageProvider);
    })
    .ConfigureApiBehaviorOptions(options => options.SuppressModelStateInvalidFilter = true);
// Uploaded files (user decision 2026-10-08): contents in a server folder (Files:Path; empty: App_Data/Files), short-lived
// signed links given with the screens that show them (a FileRef in any answer is written with its link).
builder.Services.Configure<App.Domain.Options.FileOption>(builder.Configuration.GetSection(App.Domain.Options.FileOption.Key));
builder.Services.AddSingleton<App.Application.Features.Files.IFileStore>(new App.Persistence.Files.LocalFileStore(Path.GetFullPath(
    builder.Configuration[$"{App.Domain.Options.FileOption.Key}:Path"] is { Length: > 0 } filesPath
        ? Path.Combine(builder.Environment.ContentRootPath, filesPath)
        : Path.Combine(builder.Environment.ContentRootPath, "App_Data", "Files"))));
// The work tracker's settings ("Tickets" in appsettings.json; the defaults apply without it).
builder.Services.Configure<App.Domain.Options.TicketOption>(builder.Configuration.GetSection(App.Domain.Options.TicketOption.Key));
builder.Services.Configure<App.Domain.Options.CacheOption>(builder.Configuration.GetSection(App.Domain.Options.CacheOption.Key));
// The chat's settings ("Chat" in appsettings.json; the defaults apply without it).
builder.Services.Configure<App.Domain.Options.ChatOption>(builder.Configuration.GetSection(App.Domain.Options.ChatOption.Key));
// The assistant ("Assistant" in appsettings; the defaults apply without it): its model runs on a computer of the customer's
// (the Arvord AI app with Ollama), which connects out to this server; it is on while an administrator has one switched on.
builder.Services.Configure<App.Domain.Options.AssistantOption>(builder.Configuration.GetSection(App.Domain.Options.AssistantOption.Key));
builder.Services.AddSingleton<AssistantLink>();
builder.Services.AddSingleton<App.Application.Features.Assistant.IAssistantModel>(services => services.GetRequiredService<AssistantLink>());
builder.Services.AddSingleton<App.Application.Features.Assistant.IAssistantLink>(services => services.GetRequiredService<AssistantLink>());
builder.Services.AddSingleton<App.Application.Features.Assistant.IAssistantCodes, AssistantCodes>();
// The code host's hooks' secret, kept protected with the same keys (App_Data/keys).
builder.Services.AddSingleton<App.Application.Features.CodeHosts.ICodeHostSecrets, CodeHostSecrets>();
builder.Services.AddSingleton<AssistantQueue>();
builder.Services.AddSingleton<App.Application.Features.Assistant.IAssistantQueue>(services => services.GetRequiredService<AssistantQueue>());
builder.Services.AddHostedService(services => services.GetRequiredService<AssistantQueue>());
// Sign-in (user decision 2026-10-27): e-mail + password, our own hashing; access tokens checked on every request; the
// server's keys (Data Protection) in App_Data/keys. Every endpoint needs a signed-in person unless it is [AllowAnonymous].
builder.AddSignIn();
// The server's one address (Server:Address, user decision 2026-11-05; the older Frontend:Address while it is not given):
// people open the web pages there, the API answers there, the phone app is built with it.
builder.Services.Configure<App.Domain.Options.ServerOption>(server => server.Address =
    builder.Configuration[$"{App.Domain.Options.ServerOption.Key}:Address"] is { Length: > 0 } address
        ? address
        : builder.Configuration[App.Domain.Options.ServerOption.OlderKey]);
// Live news for the open screens: the connections in this server's memory, and the tickets they open with.
builder.Services.AddSingleton<RealtimeHub>();
builder.Services.AddSingleton<App.Application.Features.Realtime.IRealtime>(services => services.GetRequiredService<RealtimeHub>());
builder.Services.AddSingleton<App.Application.Features.Realtime.IPresence>(services => services.GetRequiredService<RealtimeHub>());
builder.Services.AddSingleton<App.Application.Features.Realtime.IRealtimeTickets, RealtimeTickets>();
// Meetings ("Meetings" in appsettings.json; the defaults apply without it): the API runs the media server (LiveKit) itself
// and relays the browsers' signaling to it; who is in a meeting is known from those connections.
builder.Services.Configure<App.Domain.Options.MeetingOption>(builder.Configuration.GetSection(App.Domain.Options.MeetingOption.Key));
builder.Services.AddSingleton<MeetingPresence>();
builder.Services.AddSingleton<LiveKitServer>();
builder.Services.AddSingleton<App.Application.Features.Meetings.IMediaServer>(services => services.GetRequiredService<LiveKitServer>());
builder.Services.AddHostedService(services => services.GetRequiredService<LiveKitServer>());
// Push notifications to the phones ("Push" in appsettings.json; the keys in App_Data/push): sent in the background,
// straight to Apple for iPhones and through Google's FCM for Android; without keys nothing is pushed.
builder.Services.Configure<App.Domain.Options.PushOption>(builder.Configuration.GetSection(App.Domain.Options.PushOption.Key));
builder.Services.AddSingleton<IPushSender, ApplePush>();
builder.Services.AddSingleton<IPushSender, GooglePush>();
builder.Services.AddSingleton<PushQueue>();
builder.Services.AddSingleton<App.Application.Features.Info.IProductVersion, ProductVersion>();
builder.Services.AddSingleton<App.Application.Features.Push.IPush>(services => services.GetRequiredService<PushQueue>());
builder.Services.AddHostedService(services => services.GetRequiredService<PushQueue>());
builder.Services.AddSingleton<App.Application.Features.Files.IFileLinks, FileLinks>();
builder.Services.AddOptions<Microsoft.AspNetCore.Mvc.JsonOptions>()
    .Configure<App.Application.Features.Files.IFileLinks, App.Application.Features.Files.IFileFacts>(
        (json, links, facts) => json.JsonSerializerOptions.Converters.Add(new FileRefJsonConverter(links, facts)))
    // A state in a list cell (SDK 1.17, CellState): { text, tone, detail }, its tone by name.
    .Configure(json => json.JsonSerializerOptions.Converters.Add(new CellStateJsonConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddRepositories(builder.Configuration).AddServices(builder.Configuration);
// Process code (forms, path conditions, action handlers): this is the only place that knows its assembly.
builder.Services.AddProcesses(typeof(ProcessesAssembly).Assembly);
// The installation report (README "To do" 25, user decisions 2026-11-19): once a month this server tells arvord.com that it
// runs - its address, version and how many people - and hears the newest version; one try, never on a development machine.
builder.Services.AddSingleton<App.Application.Features.Installation.IInstallationState, InstallationStateFile>();
builder.Services.AddSingleton<App.Application.Features.Installation.IInstallationLink, InstallationLink>();
builder.Services.AddSingleton<App.Application.Features.Installation.IInstallationReporter>(services =>
    ActivatorUtilities.CreateInstance<App.Application.Features.Installation.InstallationReporter>(services, !builder.Environment.IsDevelopment()));
// What time starts: scheduled starts and step timers, once due (every server, every minute); the installation report too.
builder.Services.AddHostedService<TimerRunner>();
// The designer writes path-condition files into App.Processes only on a development machine
// (README decision 4); elsewhere NoProcessCode stays registered and the endpoint answers 404.
if (builder.Environment.IsDevelopment() && builder.Configuration["ProcessCode:Path"] is string processCodePath)
{
    builder.Services.AddSingleton<IProcessCodeWriter>(services => new ProcessCodeFileWriter(
        Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, processCodePath)),
        services.GetRequiredService<IPageStore>()));
    // ...and opens them in an editor installed there (Visual Studio / VS Code).
    builder.Services.AddSingleton<ICodeEditors, CodeEditors>();
    // ...and runs the process code as it is saved: compiled in memory on each change, no restart.
    builder.Services.AddSingleton(services => new LiveProcessCode(
        Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, processCodePath)),
        typeof(ProcessesAssembly).Assembly,
        services.GetRequiredService<IProcessCatalog>(),
        services.GetRequiredService<IServiceScopeFactory>(),
        services.GetRequiredService<ILogger<LiveProcessCode>>()));
    builder.Services.AddSingleton<IProcessCodeState>(services => services.GetRequiredService<LiveProcessCode>());
    builder.Services.AddHostedService(services => services.GetRequiredService<LiveProcessCode>());
}
// Page folders (App.Processes/<Process>/Pages/<Name>/page.html, .css, .js): the source folder on a development machine
// (a saved page shows at once), the build output elsewhere.
// The same root serves the process's custom page components (/processes/components/{name}.js).
var processFiles = builder.Environment.IsDevelopment() && builder.Configuration["ProcessCode:Path"] is string pagesPath
    ? Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, pagesPath))
    : AppContext.BaseDirectory;
builder.Services.AddSingleton<IPageStore>(new PageFileStore(processFiles));
builder.Services.AddScoped(typeof(NotFoundFilter<>));
builder.Services.AddExceptionHandler<CriticalExceptionHandler>();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var app = builder.Build();
app.UpgradeDatabase();
app.RunStartupChecks();
app.RunSignInChecks();
// First, so everything after it sees the person's own address and scheme (only with ReverseProxy:Addresses).
app.UseReverseProxy();
app.UseExceptionHandler(x => { });

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// The frontend is served from this same origin (its pages need no address); the server's address is checked once.
app.CheckServerAddress();
app.UseFrontend();
app.MapProcessComponents(processFiles);
app.MapRealtime();
app.MapMeetings();
app.MapAssistantLink();

app.UseCompanyLanguage();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

/// <summary>The API's entry point; public so the test kit (App.Testing) can start the API in its own process.</summary>
public partial class Program;
