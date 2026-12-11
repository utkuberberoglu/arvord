using App.Application.Contracts.Persistence;
using App.Application.Features.Chat;
using App.Application.Features.Engine;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Net;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// Runs what time starts (user decision 2026-10-07), on every server, every interval: the scheduled starts that are
    /// due (IStartSchedules -> IWorkflowEngine.ScheduledStartAsync), then the step timers that are due (IStepTimers ->
    /// IWorkflowEngine.TimerActAsync) - one item per scope, so one failing item never touches the next. A failure the
    /// engine calls Conflict is tried again next time; any other is recorded on the item (TemplateWorkflowSchedules.Problem,
    /// WorkflowSteps.TimerProblem) and not tried again. A step timer acts once even on several servers (the action column
    /// is a concurrency token); a schedule should run on one server only (Timers:Schedules = false on the others).
    /// Interval: Timers:IntervalSeconds (default 60; a minute is the smallest unit of both).
    /// It also ends the audit log's retention: entries older than Audit:RetentionDays are deleted (not set: kept; the
    /// period is the customer's, by their law - KVKK/GDPR - never the product's) - and the chat's (Chat:RetentionDays,
    /// IChatRetention) and the sign-in events' (Auth:SignInRetentionDays), at most once an hour - and ends the meetings
    /// nobody has been in for a while. Last in each round, the installation report (IInstallationReporter): a date compared
    /// in memory, and once a month its one try.
    /// </summary>
    public sealed class TimerRunner(IServiceScopeFactory scopes, IConfiguration configuration, IOptions<ChatOption> chatOptions,
        App.Application.Features.Installation.IInstallationReporter installation, ILogger<TimerRunner> logger) : BackgroundService
    {
        private const int DefaultIntervalSeconds = 60;
        // The chat's retention is about days: looking once an hour is enough (it reads the whole message table).
        private static readonly TimeSpan ChatRetentionEvery = TimeSpan.FromHours(1);
        private DateTime chatRetentionNext = DateTime.MinValue;
        private DateTime signInRetentionNext = DateTime.MinValue;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var interval = TimeSpan.FromSeconds(Math.Max(5, configuration.GetValue("Timers:IntervalSeconds", DefaultIntervalSeconds)));
            var schedules = configuration.GetValue("Timers:Schedules", true);
            using var timer = new PeriodicTimer(interval);
            do
            {
                try
                {
                    App.Application.Texts.Text.Language = await scopes.CompanyLanguageAsync(); // what it writes, in the company's language
                    if (schedules)
                        await RunAsync("Scheduled start", services => services.GetRequiredService<IStartSchedules>().DueAsync(DateTime.UtcNow),
                            (services, id) => services.GetRequiredService<IWorkflowEngine>().ScheduledStartAsync(id),
                            (services, id, why) => services.GetRequiredService<IStartSchedules>().RecordProblemAsync(id, why), stoppingToken);
                    await EndRetentionAsync();
                    await EndChatRetentionAsync();
                    await EndSignInRetentionAsync();
                    await EndIdleMeetingsAsync();
                    await RunAsync("Step timer", services => services.GetRequiredService<IStepTimers>().DueAsync(DateTime.UtcNow),
                        (services, id) => services.GetRequiredService<IWorkflowEngine>().TimerActAsync(id),
                        (services, id, why) => services.GetRequiredService<IStepTimers>().RecordProblemAsync(id, why), stoppingToken);
                    // A step that moves on by itself once its sub-processes have all finished (2026-11-15); what stops it is
                    // written as a timer's problem is.
                    await RunAsync("Sub-processes done", services => services.GetRequiredService<ISubProcessSteps>().DueAsync(),
                        (services, id) => services.GetRequiredService<IWorkflowEngine>().SubProcessesDoneActAsync(id),
                        (services, id, why) => services.GetRequiredService<IStepTimers>().RecordProblemAsync(id, why), stoppingToken);
                    await installation.RunAsync(DateTime.UtcNow, stoppingToken);
                }
                catch (Exception error) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(error, "Timers could not run; trying again in {Interval}.", interval);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        private async Task EndRetentionAsync()
        {
            if (configuration.GetValue<int?>("Audit:RetentionDays") is not int days || days <= 0)
                return;
            using var scope = scopes.CreateScope();
            var deleted = await scope.ServiceProvider.GetRequiredService<IAuditLogStore>().DeleteOlderThanAsync(DateTime.UtcNow.AddDays(-days));
            if (deleted > 0)
                logger.LogInformation("Audit log: {Count} entries older than {Days} days deleted (retention).", deleted, days);
        }

        // The meetings nobody has been in for Meetings:EmptyMinutes end (their cards say so).
        private async Task EndIdleMeetingsAsync()
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<App.Application.Features.Meetings.IMeetingService>().EndIdleAsync();
            }
            catch (Exception error)
            {
                logger.LogError(error, "Idle meetings could not be ended; trying again next time.");
            }
        }

        private async Task EndChatRetentionAsync()
        {
            if (chatOptions.Value.RetentionDays is not int days || days <= 0 || DateTime.UtcNow < chatRetentionNext)
                return;
            chatRetentionNext = DateTime.UtcNow + ChatRetentionEvery;
            try
            {
                using var scope = scopes.CreateScope();
                var deleted = await scope.ServiceProvider.GetRequiredService<IChatRetention>().DeleteOlderThanAsync(DateTime.UtcNow.AddDays(-days));
                if (deleted > 0)
                    logger.LogInformation("Chat: {Count} messages older than {Days} days deleted (retention).", deleted, days);
            }
            catch (Exception error)
            {
                // the step timers still run; the retention is tried again in an hour
                logger.LogError(error, "Chat retention could not run; trying again in {Every}.", ChatRetentionEvery);
            }
        }

        // Like the chat's: once an hour; a person's events that their lockout depends on stay (ISignInAdmin).
        private async Task EndSignInRetentionAsync()
        {
            if (DateTime.UtcNow < signInRetentionNext)
                return;
            signInRetentionNext = DateTime.UtcNow + ChatRetentionEvery;
            try
            {
                using var scope = scopes.CreateScope();
                var deleted = await scope.ServiceProvider.GetRequiredService<App.Application.Features.Auth.ISignInAdmin>().EndRetentionAsync(DateTime.UtcNow);
                if (deleted > 0)
                    logger.LogInformation("Sign-ins: {Count} events deleted (retention).", deleted);
            }
            catch (Exception error)
            {
                logger.LogError(error, "Sign-in retention could not run; trying again in {Every}.", ChatRetentionEvery);
            }
        }

        private async Task RunAsync(string what, Func<IServiceProvider, Task<IReadOnlyList<Guid>>> due,
            Func<IServiceProvider, Guid, Task<EngineResult>> run, Func<IServiceProvider, Guid, string, Task> record, CancellationToken stoppingToken)
        {
            IReadOnlyList<Guid> ids;
            using (var scope = scopes.CreateScope())
                ids = await due(scope.ServiceProvider);
            foreach (var id in ids)
            {
                if (stoppingToken.IsCancellationRequested)
                    return;
                EngineResult result;
                using (var scope = scopes.CreateScope())
                    result = await run(scope.ServiceProvider, id);
                if (result.Succeeded)
                {
                    logger.LogInformation("{What} {Id} ran.", what, id);
                    continue;
                }
                if (result.ErrorStatus == HttpStatusCode.Conflict)
                {
                    logger.LogInformation("{What} {Id} waits: {Reason}", what, id, result.Error);
                    continue;
                }
                logger.LogWarning("{What} {Id} could not run: {Reason}", what, id, result.Error);
                using (var scope = scopes.CreateScope())
                    await record(scope.ServiceProvider, id, result.Error ?? App.Application.Texts.Text.Of("api.couldNotRun"));
            }
        }
    }
}
