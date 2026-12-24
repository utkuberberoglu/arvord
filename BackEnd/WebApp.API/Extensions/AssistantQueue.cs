using App.Application.Features.Assistant;
using App.Application.Features.Chat;
using App.Application.Features.Realtime;
using App.Domain.Options;
using Microsoft.Extensions.Options;
using System.Threading.Channels;

namespace CleanApp.API.Extensions
{
    /// <summary>
    /// The assistant's answers: written one at a time in the background, since the model can write only one at a speed worth
    /// waiting for. The person sees it typing while the model reads, then the text as it is written (ChatNews.AssistantText);
    /// the finished answer is saved as a message. The rights were checked when the question was asked (AssistantService):
    /// nothing here reads as a person.
    /// </summary>
    public sealed class AssistantQueue(
        IAssistantModel model,
        IRealtime realtime,
        IServiceScopeFactory scopes,
        IOptions<AssistantOption> options,
        ILogger<AssistantQueue> logger) : BackgroundService, IAssistantQueue
    {
        // Less than the time the chat screen keeps "is typing" on.
        private static readonly TimeSpan TypingEvery = TimeSpan.FromSeconds(4);
        // The text so far goes at most this often: smooth enough to read, light on the live connection.
        private static readonly TimeSpan TextEvery = TimeSpan.FromMilliseconds(500);
        private const int MostWaiting = 1000;

        private readonly Channel<AssistantJob> jobs = Channel.CreateBounded<AssistantJob>(
            new BoundedChannelOptions(MostWaiting) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

        public void Add(AssistantJob job) => jobs.Writer.TryWrite(job);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var job in jobs.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    App.Application.Texts.Text.Language = await scopes.CompanyLanguageAsync();
                    var text = job.Answer ?? await WriteAsync(job, job.Prompt!, stoppingToken)
                        ?? App.Application.Texts.Text.Of("assistant.notAvailable", new { name = options.Value.Name });
                    using var scope = scopes.CreateScope();
                    var problem = await scope.ServiceProvider.GetRequiredService<IChatService>().PostAnswerAsync(job.ChannelId, job.ParentId, text);
                    if (problem is not null)
                        logger.LogWarning("The assistant's answer was not written in {ChannelId}: {Problem}", job.ChannelId, problem.Message);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception problem)
                {
                    logger.LogError(problem, "The assistant's answer failed in {ChannelId}", job.ChannelId);
                }
            }
        }

        private async Task<string?> WriteAsync(AssistantJob job, AssistantPrompt prompt, CancellationToken stopping)
        {
            var lastText = DateTime.MinValue;
            var hasText = false;
            void Show(string text)
            {
                hasText = true;
                var now = DateTime.UtcNow;
                if (now - lastText < TextEvery)
                    return;
                lastText = now;
                realtime.Send([job.OwnerId], new RealtimeEvent(ChatNews.AssistantText, new { channelId = job.ChannelId, parentId = job.ParentId, text }));
            }

            var writing = model.WriteAsync(prompt.Instructions, prompt.Question, Show, stopping);
            while (!writing.IsCompleted)
            {
                if (!hasText)
                    realtime.Send([job.OwnerId], new RealtimeEvent(ChatNews.Typing,
                        new { channelId = job.ChannelId, userId = App.Domain.Entities.Actor.AssistantId, name = options.Value.Name }));
                await Task.WhenAny(writing, Task.Delay(TypingEvery, stopping));
            }
            return await writing;
        }
    }
}
