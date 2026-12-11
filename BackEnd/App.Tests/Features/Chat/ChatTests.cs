using App.Application.Features.Chat;
using App.Testing;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Chat
{
    /// <summary>
    /// The chat (BackEnd/CLAUDE.md "Chat", phases 1-3): a public channel everyone sees and writes in (writing is joining); a
    /// private one only its list sees - not even an administrator, nor a direct message; numbers under the channel's lock,
    /// one by one; replies one level deep, counted neither as unread nor moving the read marker; a mention told only to
    /// someone who can see the channel; a reaction given again is taken back; only the writer edits; deletion is soft; an
    /// archived channel takes no message; the message length limit; search.
    /// </summary>
    public sealed class ChatTests
    {
        private static string ChannelName() => "team-" + ApiHost.Unique();

        private static async Task<ChatChannelDto> OpenAsync(Person who, string kind, params Guid[] people)
        {
            var list = people.Select(p => Who.Person(p)).ToList();
            var chat = (await who.Api.Post<ChatDto>("api/Chat/Channels",
                new CreateChannelRequest(kind, ChannelName(), null, kind == "Private" ? list : null))).Ok();
            return chat.Channel!;
        }

        private static async Task<ChatMessageDto> PostAsync(Person who, Guid channel, string body, Guid? parent = null) =>
            (await who.Api.Post<ChatMessageDto>($"api/Chat/Channels/{channel}/Messages", new PostMessageRequest(body, parent))).Ok();

        private static async Task<ChatChannelItemDto?> SidebarRowAsync(Person who, Guid channel)
        {
            var chat = (await who.Api.Get<ChatDto>("api/Chat")).Ok();
            return chat.Channels.Concat(chat.Directs).FirstOrDefault(c => c.Id == channel);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Everyone_sees_a_public_channel_and_writing_in_it_joins_it(string engine)
        {
            var host = await Hosts.For(engine);
            var owner = await host.NewPersonAsync(null, "Owner");
            var other = await host.NewPersonAsync(null, "Other");
            var channel = await OpenAsync(owner, "Public");

            var seen = (await other.Api.Get<ChatDto>($"api/Chat?channel={channel.Id}")).Ok().Channel!;
            Assert.True(seen.CanWrite, "anyone may write in a public channel");
            Assert.False(seen.IsJoined);
            await PostAsync(other, channel.Id, "Hello");
            Assert.NotNull(await SidebarRowAsync(other, channel.Id));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_private_channel_is_seen_only_by_its_list_not_by_an_administrator(string engine)
        {
            var host = await Hosts.For(engine);
            var owner = await host.NewPersonAsync(null, "Owner");
            var member = await host.NewPersonAsync(null, "Member");
            var outsider = await host.NewPersonAsync(null, "Outsider");
            var channel = await OpenAsync(owner, "Private", member.Id);
            await PostAsync(owner, channel.Id, "Only for us");

            (await member.Api.Get<ChatDto>($"api/Chat?channel={channel.Id}")).Ok();
            Assert.False((await outsider.Api.Get<ChatMessagesDto>($"api/Chat/Channels/{channel.Id}/Messages")).IsSuccess, "an outsider reads nothing");
            Assert.False((await outsider.Api.Post<ChatMessageDto>($"api/Chat/Channels/{channel.Id}/Messages", new PostMessageRequest("me too"))).IsSuccess,
                "an outsider writes nothing");
            Assert.False((await (await host.Admin()).Api.Get<ChatMessagesDto>($"api/Chat/Channels/{channel.Id}/Messages")).IsSuccess,
                "an administrator cannot see a private channel");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_direct_message_is_its_peoples_only_and_opening_it_again_finds_the_same_one(string engine)
        {
            var host = await Hosts.For(engine);
            var one = await host.NewPersonAsync(null, "One");
            var two = await host.NewPersonAsync(null, "Two");
            var first = (await one.Api.Post<ChatDto>("api/Chat/Direct", new OpenDirectRequest([two.Id]))).Ok().Channel!;
            var again = (await two.Api.Post<ChatDto>("api/Chat/Direct", new OpenDirectRequest([one.Id]))).Ok().Channel!;
            Assert.Equal(first.Id, again.Id);
            await PostAsync(one, first.Id, "Private words");
            Assert.False((await (await host.Admin()).Api.Get<ChatMessagesDto>($"api/Chat/Channels/{first.Id}/Messages")).IsSuccess,
                "an administrator cannot read a direct message");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Messages_written_at_the_same_moment_get_one_number_each_in_order(string engine)
        {
            var host = await Hosts.For(engine);
            var owner = await host.NewPersonAsync(null, "Owner");
            var writers = new List<Person> { owner };
            for (var i = 0; i < 4; i++)
                writers.Add(await host.NewPersonAsync(null, "Writer"));
            var channel = await OpenAsync(owner, "Public");

            var posted = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => PostAsync(writers[i % writers.Count], channel.Id, $"message {i}")));
            var numbers = posted.Select(m => m.Number).OrderBy(n => n).ToList();
            Assert.Equal(numbers.Distinct().Count(), numbers.Count);
            Assert.Equal(Enumerable.Range(numbers[0], numbers.Count), numbers);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_reply_to_a_reply_goes_to_the_same_thread(string engine)
        {
            var host = await Hosts.For(engine);
            var owner = await host.NewPersonAsync(null, "Owner");
            var channel = await OpenAsync(owner, "Public");
            var root = await PostAsync(owner, channel.Id, "Question");
            var reply = await PostAsync(owner, channel.Id, "Answer", root.Id);
            var replyToReply = await PostAsync(owner, channel.Id, "Answer to the answer", reply.Id);
            Assert.Equal(root.Id, reply.ParentId);
            Assert.Equal(root.Id, replyToReply.ParentId);
            var thread = (await owner.Api.Get<ChatThreadDto>($"api/Chat/Messages/{root.Id}/Thread")).Ok();
            Assert.Equal(2, thread.Replies.Count);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Replies_are_not_unread_main_messages_are(string engine)
        {
            var host = await Hosts.For(engine);
            var owner = await host.NewPersonAsync(null, "Owner");
            var reader = await host.NewPersonAsync(null, "Reader");
            var channel = await OpenAsync(owner, "Public");
            var root = await PostAsync(owner, channel.Id, "First");
            await PostAsync(reader, channel.Id, "I am here"); // joins
            var last = (await reader.Api.Get<ChatMessagesDto>($"api/Chat/Channels/{channel.Id}/Messages")).Ok().Messages.Max(m => m.Number);
            (await reader.Api.Put<ChatChannelItemDto>($"api/Chat/Channels/{channel.Id}/Read", new ReadChannelRequest(last))).Ok();
            Assert.Equal(0, (await SidebarRowAsync(reader, channel.Id))!.Unread);

            await PostAsync(owner, channel.Id, "A reply", root.Id);
            Assert.Equal(0, (await SidebarRowAsync(reader, channel.Id))!.Unread);
            await PostAsync(owner, channel.Id, "Something new");
            Assert.Equal(1, (await SidebarRowAsync(reader, channel.Id))!.Unread);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_mention_is_told_to_the_mentioned_person_who_can_see_the_channel_and_to_nobody_else(string engine)
        {
            var host = await Hosts.For(engine);
            var owner = await host.NewPersonAsync(null, "Owner");
            var member = await host.NewPersonAsync(null, "Member");
            var outsider = await host.NewPersonAsync(null, "Outsider");
            var channel = await OpenAsync(owner, "Private", member.Id);
            await using var memberLive = await Live.OpenAsync(host, member);
            await using var outsiderLive = await Live.OpenAsync(host, outsider);

            var message = await PostAsync(owner, channel.Id, $"<@{member.Id}> and <@{outsider.Id}>, look");
            Assert.Equal(2, message.Mentions.Count);
            Assert.NotNull(await memberLive.WaitForAsync(ChatNews.Mentioned, n => n.Id("channelId") == channel.Id));
            Assert.Null(await outsiderLive.WaitForAsync(ChatNews.Mentioned, milliseconds: 1500));
            Assert.Null(await outsiderLive.WaitForAsync(ChatNews.MessageAdded, n => n.Id("channelId") == channel.Id, 500));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_reaction_given_again_is_taken_back(string engine)
        {
            var host = await Hosts.For(engine);
            var owner = await host.NewPersonAsync(null, "Owner");
            var channel = await OpenAsync(owner, "Public");
            var message = await PostAsync(owner, channel.Id, "Nice");
            var given = (await owner.Api.Post<ChatMessageDto>($"api/Chat/Messages/{message.Id}/Reactions", new ReactRequest("👍"))).Ok();
            var reaction = Assert.Single(given.Reactions);
            Assert.True(reaction.Mine);
            Assert.Equal(1, reaction.Count);
            var taken = (await owner.Api.Post<ChatMessageDto>($"api/Chat/Messages/{message.Id}/Reactions", new ReactRequest("👍"))).Ok();
            Assert.Empty(taken.Reactions);
            Assert.False((await owner.Api.Post<ChatMessageDto>($"api/Chat/Messages/{message.Id}/Reactions", new ReactRequest("nice"))).IsSuccess,
                "a reaction is an emoji");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Only_the_writer_edits_a_message_and_it_shows_as_edited(string engine)
        {
            var host = await Hosts.For(engine);
            var owner = await host.NewPersonAsync(null, "Owner");
            var other = await host.NewPersonAsync(null, "Other");
            var channel = await OpenAsync(owner, "Public");
            var message = await PostAsync(owner, channel.Id, "Draft");
            Assert.False((await other.Api.Put<ChatMessageDto>($"api/Chat/Messages/{message.Id}", new EditMessageRequest("Hijacked"))).IsSuccess);
            var edited = (await owner.Api.Put<ChatMessageDto>($"api/Chat/Messages/{message.Id}", new EditMessageRequest("Final"))).Ok();
            Assert.True(edited.IsEdited);
            Assert.Equal("Final", edited.Body);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_deleted_message_stays_as_deleted_and_loses_its_pin(string engine)
        {
            var host = await Hosts.For(engine);
            var owner = await host.NewPersonAsync(null, "Owner");
            var channel = await OpenAsync(owner, "Public");
            var message = await PostAsync(owner, channel.Id, "To be removed");
            (await owner.Api.Put<ChatMessageDto>($"api/Chat/Messages/{message.Id}/Pin", new PinRequest(true))).Ok();
            Assert.Single((await owner.Api.Get<ChatHitsDto>($"api/Chat/Channels/{channel.Id}/Pinned")).Ok().Hits);

            var deleted = (await owner.Api.Delete<ChatMessageDto>($"api/Chat/Messages/{message.Id}")).Ok();
            Assert.True(deleted.IsDeleted);
            var listed = (await owner.Api.Get<ChatMessagesDto>($"api/Chat/Channels/{channel.Id}/Messages")).Ok().Messages.Single(m => m.Id == message.Id);
            Assert.True(listed.IsDeleted, "the message stays in its place, deleted");
            Assert.True(string.IsNullOrEmpty(listed.Body), "its text is not shown any more");
            Assert.Empty((await owner.Api.Get<ChatHitsDto>($"api/Chat/Channels/{channel.Id}/Pinned")).Ok().Hits);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_archived_channel_takes_no_message(string engine)
        {
            var host = await Hosts.For(engine);
            var owner = await host.NewPersonAsync(null, "Owner");
            var channel = await OpenAsync(owner, "Public");
            (await owner.Api.Post<ChatDto>($"api/Chat/Channels/{channel.Id}/Archive")).Ok();
            Assert.False((await owner.Api.Post<ChatMessageDto>($"api/Chat/Channels/{channel.Id}/Messages", new PostMessageRequest("Late"))).IsSuccess);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_message_longer_than_the_limit_is_refused(string engine)
        {
            var host = await Hosts.For(engine);
            var owner = await host.NewPersonAsync(null, "Owner");
            var channel = await OpenAsync(owner, "Public");
            var refused = await owner.Api.Post<ChatMessageDto>($"api/Chat/Channels/{channel.Id}/Messages", new PostMessageRequest(new string('a', 10_001)));
            Assert.Equal(HttpStatusCode.BadRequest, refused.Status);
            await PostAsync(owner, channel.Id, new string('a', 10_000));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_channel_name_is_taken_once(string engine)
        {
            var host = await Hosts.For(engine);
            var owner = await host.NewPersonAsync(null, "Owner");
            var name = ChannelName();
            (await owner.Api.Post<ChatDto>("api/Chat/Channels", new CreateChannelRequest("Public", name, null, null))).Ok();
            Assert.False((await owner.Api.Post<ChatDto>("api/Chat/Channels", new CreateChannelRequest("Public", name, null, null))).IsSuccess);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Search_finds_words_without_accents_and_never_in_a_channel_one_cannot_see(string engine)
        {
            var host = await Hosts.For(engine);
            var owner = await host.NewPersonAsync(null, "Owner");
            var member = await host.NewPersonAsync(null, "Member");
            var outsider = await host.NewPersonAsync(null, "Outsider");
            var channel = await OpenAsync(owner, "Private", member.Id);
            var word = "zümrüt" + ApiHost.Unique();
            await PostAsync(owner, channel.Id, $"Toplantı notu {word} İstanbul");

            var found = (await member.Api.Get<ChatHitsDto>($"api/Chat/Search?q={Uri.EscapeDataString(word.Replace('ü', 'u'))}")).Ok();
            if (found.Unavailable is not null)
            {
                Assert.Equal("SqlServer", engine); // only a SQL Server without Full-Text Search says so - and must say it
                return;
            }
            Assert.Single(found.Hits, h => h.ChannelId == channel.Id);
            Assert.DoesNotContain((await outsider.Api.Get<ChatHitsDto>($"api/Chat/Search?q={Uri.EscapeDataString(word)}")).Ok().Hits, h => h.ChannelId == channel.Id);
        }
    }
}
