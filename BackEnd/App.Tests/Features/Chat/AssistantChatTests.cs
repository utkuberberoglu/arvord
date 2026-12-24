using App.Application.Features.Assistant;
using App.Application.Features.Chat;
using App.Domain.Entities;
using App.Repositories;
using App.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace App.Tests.Features.Chat
{
    /// <summary>
    /// A person's conversation with the assistant, on or off (BackEnd/CLAUDE.md "The assistant"; owner's decision
    /// 2026-12-04): once it exists it is always listed with its messages; while the assistant is off it is read only - no dot,
    /// a message to it is refused with the sentence the screen shows in place of the box - and none is offered to someone who
    /// has none yet; switched on again it takes messages, and everyone online hears the switch. What it has unread counts in
    /// the badge as it is listed, and reading it clears both.
    /// </summary>
    public sealed class AssistantChatTests
    {
        private const string Computer = "assistant-chat-tests";

        // The assistant on or off, as an administrator switches it in Administration → Assistant. Its computer is paired
        // once - pairing needs the app, so its row is written here - and never connects (an answer says it is not available).
        private static async Task SwitchAsync(ApiHost host, bool on)
        {
            Guid id;
            using (var scope = host.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var machine = db.AssistantMachines.FirstOrDefault(m => m.Name == Computer);
                if (machine is null)
                {
                    machine = new AssistantMachine
                    {
                        Id = Guid.NewGuid(),
                        Name = Computer,
                        Keyhash = AssistantMachineRules.HashOf(AssistantMachineRules.NewKey()),
                        Createdat = DateTime.UtcNow
                    };
                    db.AssistantMachines.Add(machine);
                    await db.SaveChangesAsync();
                }
                id = machine.Id;
            }
            (await (await host.Admin()).Api.Put<AssistantStatusDto>($"api/Assistant/Machines/{id}/On", new AssistantSwitchRequest { IsOn = on })).Ok();
        }

        private static async Task<ChatChannelDto> OpenAssistantAsync(Person who) =>
            (await who.Api.Post<ChatDto>("api/Chat/Assistant")).Ok().Channel!;

        private static async Task<ChatMessageDto> PostAsync(Person who, Guid channel, string body) =>
            (await who.Api.Post<ChatMessageDto>($"api/Chat/Channels/{channel}/Messages", new PostMessageRequest(body))).Ok();

        [Theory, ClassData(typeof(Engines))]
        public async Task With_the_assistant_off_someone_without_a_conversation_is_offered_none(string engine)
        {
            var host = await Hosts.For(engine);
            await SwitchAsync(host, on: false);
            var person = await host.NewPersonAsync(null, "Asker");

            Assert.Null((await person.Api.Get<ChatDto>("api/Chat")).Ok().Assistant);
            var refused = Assert.Single((await person.Api.Post<ChatDto>("api/Chat/Assistant")).Refused(HttpStatusCode.Conflict));
            Assert.Contains("cannot be reached", refused);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_conversation_stays_listed_and_readable_while_the_assistant_is_off_and_takes_messages_once_it_is_on(string engine)
        {
            var host = await Hosts.For(engine);
            await SwitchAsync(host, on: true);
            var person = await host.NewPersonAsync(null, "Asker");
            var opened = await OpenAssistantAsync(person);
            var question = await PostAsync(person, opened.Id, "Hello");

            await SwitchAsync(host, on: false);
            var chat = (await person.Api.Get<ChatDto>("api/Chat")).Ok();
            Assert.Equal(opened.Id, chat.Assistant?.Id);
            Assert.False(chat.Presence.ContainsKey(chat.Assistant!.PersonId!.Value), "off, it has no dot - as a person offline");
            var shown = await OpenAssistantAsync(person); // its row opens it, to be read
            Assert.Equal(opened.Id, shown.Id);
            Assert.False(shown.CanWrite);
            Assert.Contains(shown.Messages, m => m.Id == question.Id && !m.CanEdit);
            Assert.Contains((await person.Api.Get<ChatMessagesDto>($"api/Chat/Channels/{opened.Id}/Messages")).Ok().Messages, m => m.Id == question.Id);
            Assert.Contains("cannot be reached", shown.Unavailable);
            Assert.Contains("contact your system administrator", shown.Unavailable);
            var refused = await person.Api.Post<ChatMessageDto>($"api/Chat/Channels/{opened.Id}/Messages", new PostMessageRequest("Are you there?"));
            Assert.Equal(shown.Unavailable, Assert.Single(refused.Refused(HttpStatusCode.Conflict)));

            await SwitchAsync(host, on: true);
            var back = (await person.Api.Get<ChatDto>($"api/Chat?channel={opened.Id}")).Ok();
            Assert.True(back.Channel!.CanWrite);
            Assert.Null(back.Channel.Unavailable);
            Assert.True(back.Presence.ContainsKey(back.Assistant!.PersonId!.Value), "on, it has its dot");
            await PostAsync(person, opened.Id, "Back again");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_answer_unread_while_the_assistant_is_off_counts_where_it_is_listed_until_it_is_read(string engine)
        {
            var host = await Hosts.For(engine);
            await SwitchAsync(host, on: true);
            var person = await host.NewPersonAsync(null, "Asker");
            var opened = await OpenAssistantAsync(person);
            await using var live = await Live.OpenAsync(host, person);
            await PostAsync(person, opened.Id, "Hello");
            Assert.NotNull(await live.WaitForAsync(ChatNews.Notify, n => n.Id("channelId") == opened.Id, 10_000)); // its answer

            await SwitchAsync(host, on: false);
            Assert.NotNull(await live.WaitForAsync(AssistantNews.Switched));
            Assert.Equal(1, (await person.Api.Get<ChatDto>("api/Chat")).Ok().Assistant!.Unread);
            Assert.Equal(1, (await person.Api.Get<ChatBadgeDto>("api/Chat/Badge")).Ok().Count);

            var last = (await person.Api.Get<ChatMessagesDto>($"api/Chat/Channels/{opened.Id}/Messages")).Ok().Messages.Max(m => m.Number);
            (await person.Api.Put<ChatChannelItemDto>($"api/Chat/Channels/{opened.Id}/Read", new ReadChannelRequest(last))).Ok();
            var badge = (await person.Api.Get<ChatBadgeDto>("api/Chat/Badge")).Ok();
            Assert.Equal(0, badge.Count);
            Assert.False(badge.HasUnread);
        }
    }
}
