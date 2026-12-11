using App.Application.Features.Chat;
using App.Application.Features.Meetings;
using App.Testing;
using System.Net;

namespace App.Tests.Features.Meetings
{
    /// <summary>
    /// Meetings (BackEnd/CLAUDE.md "Phase 4 — meetings", "Meeting additions"): started from a conversation, its card is a
    /// message there; anyone in the organization with the link may join - a private channel's meeting too - but who cannot
    /// see the conversation does not see its name; hosts are the starter and whoever runs the conversation, and only hosts
    /// mute, remove or lock; a locked meeting is a waiting room - knock, let in, turn away, unlocking lets every knocker in, and
    /// it unlocks by itself when the last host leaves; its chat (the card's thread) is open to whoever is in it now; the
    /// attendance is the hosts'. The media server is a stand-in (FakeMediaServer): the rules are the product's own.
    /// </summary>
    public sealed class MeetingTests
    {
        private sealed record Room(ApiHost Host, Person Starter, Person Member, Person Outsider, Guid ChannelId, Guid MeetingId, Guid CardId);

        // A private channel of the starter and a member, a meeting started in it, and someone outside the channel.
        private static async Task<Room> RoomAsync(string engine)
        {
            var host = await Hosts.For(engine);
            var starter = await host.NewPersonAsync(null, "Starter");
            var member = await host.NewPersonAsync(null, "Member");
            var outsider = await host.NewPersonAsync(null, "Outsider");
            var channel = (await starter.Api.Post<ChatDto>("api/Chat/Channels",
                new CreateChannelRequest("Private", "meet-" + ApiHost.Unique(), null, [Who.Person(member.Id)]))).Ok().Channel!;
            var started = (await starter.Api.Post<ChatMeetingStartedDto>($"api/Chat/Channels/{channel.Id}/Meeting")).Ok();
            return new Room(host, starter, member, outsider, channel.Id, started.MeetingId, started.Message.Id);
        }

        private static Task<Answer<MeetingJoinDto>> JoinAsync(Person who, Guid meeting) => who.Api.Post<MeetingJoinDto>($"api/Meetings/{meeting}/Join");

        private static async Task<string> GoInAsync(Room room, Person who)
        {
            var pass = (await JoinAsync(who, room.MeetingId)).Ok();
            Assert.False(pass.Waiting, $"{who.Name} is let straight in");
            await room.Host.MediaInAsync(pass.Pass);
            return pass.Pass;
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_started_meeting_is_a_card_in_its_conversation(string engine)
        {
            var room = await RoomAsync(engine);
            var card = (await room.Member.Api.Get<ChatMessageDto>($"api/Chat/Messages/{room.CardId}")).Ok();
            Assert.NotNull(card.Meeting);
            Assert.Equal(room.MeetingId, card.Meeting!.Id);
            Assert.False(card.Meeting.IsEnded);
            Assert.False((await room.Starter.Api.Put<ChatMessageDto>($"api/Chat/Messages/{room.CardId}", new EditMessageRequest("edited"))).IsSuccess,
                "a meeting's card is not edited");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Anyone_with_the_link_may_join_but_who_cannot_see_the_conversation_does_not_see_its_name(string engine)
        {
            var room = await RoomAsync(engine);
            var seen = (await room.Outsider.Api.Get<MeetingDto>($"api/Meetings/{room.MeetingId}")).Ok();
            Assert.True(seen.CanJoin);
            Assert.True(string.IsNullOrEmpty(seen.ChannelName), "the private channel's name is not shown to an outsider");
            Assert.False(string.IsNullOrEmpty((await JoinAsync(room.Outsider, room.MeetingId)).Ok().Pass));
            Assert.False(string.IsNullOrEmpty((await room.Member.Api.Get<MeetingDto>($"api/Meetings/{room.MeetingId}")).Ok().ChannelName));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_starter_and_who_runs_the_conversation_are_hosts_an_outsider_is_not(string engine)
        {
            var room = await RoomAsync(engine);
            Assert.True((await room.Starter.Api.Get<MeetingDto>($"api/Meetings/{room.MeetingId}")).Ok().IsHost);
            var memberRuns = (await room.Member.Api.Get<ChatDto>($"api/Chat?channel={room.ChannelId}")).Ok().Channel!.CanManage;
            Assert.Equal(memberRuns, (await room.Member.Api.Get<MeetingDto>($"api/Meetings/{room.MeetingId}")).Ok().IsHost);
            Assert.False((await room.Outsider.Api.Get<MeetingDto>($"api/Meetings/{room.MeetingId}")).Ok().IsHost);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Only_a_host_mutes_or_removes_someone(string engine)
        {
            var room = await RoomAsync(engine);
            await GoInAsync(room, room.Starter);
            await GoInAsync(room, room.Outsider);
            Assert.False((await room.Outsider.Api.Post<MeetingDto>($"api/Meetings/{room.MeetingId}/People/{room.Starter.Id}/Mute")).IsSuccess);
            Assert.False((await room.Outsider.Api.Post<MeetingDto>($"api/Meetings/{room.MeetingId}/People/{room.Starter.Id}/Remove")).IsSuccess);
            Assert.DoesNotContain(room.Host.Media.Asked, a => a.MeetingId == room.MeetingId);

            (await room.Starter.Api.Post<MeetingDto>($"api/Meetings/{room.MeetingId}/People/{room.Outsider.Id}/Mute")).Ok();
            Assert.Contains(room.Host.Media.Asked, a => a == ("Mute", room.MeetingId, room.Outsider.Id));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task In_a_locked_meeting_a_newcomer_knocks_and_a_host_lets_them_in(string engine)
        {
            var room = await RoomAsync(engine);
            await GoInAsync(room, room.Starter);
            Assert.False((await room.Outsider.Api.Put<MeetingDto>($"api/Meetings/{room.MeetingId}/Lock", new LockMeetingRequest(true))).IsSuccess,
                "only a host locks");
            (await room.Starter.Api.Put<MeetingDto>($"api/Meetings/{room.MeetingId}/Lock", new LockMeetingRequest(true))).Ok();

            var knock = (await JoinAsync(room.Outsider, room.MeetingId)).Ok();
            Assert.True(knock.Waiting, "a locked meeting makes a newcomer wait");
            Assert.True(string.IsNullOrEmpty(knock.Pass), "no pass while waiting");
            var hostView = (await room.Starter.Api.Get<MeetingDto>($"api/Meetings/{room.MeetingId}")).Ok();
            Assert.Contains(hostView.Knocking, k => k.Id == room.Outsider.Id);

            (await room.Starter.Api.Post<MeetingDto>($"api/Meetings/{room.MeetingId}/Door/{room.Outsider.Id}/LetIn")).Ok();
            var pass = (await JoinAsync(room.Outsider, room.MeetingId)).Ok();
            Assert.False(pass.Waiting);
            Assert.False(string.IsNullOrEmpty(pass.Pass));
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_knocker_turned_away_gets_no_pass(string engine)
        {
            var room = await RoomAsync(engine);
            (await room.Starter.Api.Put<MeetingDto>($"api/Meetings/{room.MeetingId}/Lock", new LockMeetingRequest(true))).Ok();
            Assert.True((await JoinAsync(room.Outsider, room.MeetingId)).Ok().Waiting);
            (await room.Starter.Api.Post<MeetingDto>($"api/Meetings/{room.MeetingId}/Door/{room.Outsider.Id}/TurnAway")).Ok();
            var again = await JoinAsync(room.Outsider, room.MeetingId);
            Assert.True(!again.IsSuccess || again.Data!.Waiting || string.IsNullOrEmpty(again.Data.Pass), "turned away: no way in");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task Unlocking_lets_every_knocker_in(string engine)
        {
            var room = await RoomAsync(engine);
            var secondOutsider = await room.Host.NewPersonAsync(null, "Outsider");
            (await room.Starter.Api.Put<MeetingDto>($"api/Meetings/{room.MeetingId}/Lock", new LockMeetingRequest(true))).Ok();
            Assert.True((await JoinAsync(room.Outsider, room.MeetingId)).Ok().Waiting);
            Assert.True((await JoinAsync(secondOutsider, room.MeetingId)).Ok().Waiting);
            (await room.Starter.Api.Put<MeetingDto>($"api/Meetings/{room.MeetingId}/Lock", new LockMeetingRequest(false))).Ok();
            Assert.False((await JoinAsync(room.Outsider, room.MeetingId)).Ok().Waiting);
            Assert.False((await JoinAsync(secondOutsider, room.MeetingId)).Ok().Waiting);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_locked_meeting_unlocks_by_itself_when_its_last_host_leaves(string engine)
        {
            var room = await RoomAsync(engine);
            var hostPass = await GoInAsync(room, room.Starter);
            (await room.Starter.Api.Put<MeetingDto>($"api/Meetings/{room.MeetingId}/Lock", new LockMeetingRequest(true))).Ok();
            Assert.True((await room.Member.Api.Get<MeetingDto>($"api/Meetings/{room.MeetingId}")).Ok().IsLocked);
            await room.Host.MediaOutAsync(hostPass);
            Assert.False((await room.Member.Api.Get<MeetingDto>($"api/Meetings/{room.MeetingId}")).Ok().IsLocked);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_meeting_chat_is_open_to_whoever_is_in_the_meeting_now(string engine)
        {
            var room = await RoomAsync(engine);
            var pass = await GoInAsync(room, room.Outsider);
            var chat = (await room.Outsider.Api.Get<MeetingDto>($"api/Meetings/{room.MeetingId}")).Ok().Chat;
            Assert.NotNull(chat);
            (await room.Outsider.Api.Post<ChatMessageDto>($"api/Chat/Channels/{room.ChannelId}/Messages", new PostMessageRequest("hello room", room.CardId))).Ok();
            Assert.False((await room.Outsider.Api.Post<ChatMessageDto>($"api/Chat/Channels/{room.ChannelId}/Messages", new PostMessageRequest("in the channel"))).IsSuccess,
                "being in the meeting opens its thread, not the private channel");

            await room.Host.MediaOutAsync(pass);
            Assert.False((await room.Outsider.Api.Post<ChatMessageDto>($"api/Chat/Channels/{room.ChannelId}/Messages", new PostMessageRequest("after leaving", room.CardId))).IsSuccess,
                "after leaving, the meeting's chat is closed to an outsider");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_attendance_shows_who_came_and_is_the_hosts_only(string engine)
        {
            var room = await RoomAsync(engine);
            await GoInAsync(room, room.Starter);
            var outsiderPass = await GoInAsync(room, room.Outsider);
            await room.Host.MediaOutAsync(outsiderPass);
            var attendance = (await room.Starter.Api.Get<MeetingAttendanceDto>($"api/Meetings/{room.MeetingId}/Attendance")).Ok();
            Assert.Contains(attendance.People, p => p.Id == room.Starter.Id && p.IsIn);
            Assert.Contains(attendance.People, p => p.Id == room.Outsider.Id && !p.IsIn && p.Joins == 1);
            Assert.False((await room.Outsider.Api.Get<MeetingAttendanceDto>($"api/Meetings/{room.MeetingId}/Attendance")).IsSuccess,
                "the attendance is the hosts'");
        }
    }
}
