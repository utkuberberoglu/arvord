using App.Application.Features.Chat;
using App.Application.Features.Versions;

namespace App.Tests.Rules
{
    /// <summary>
    /// A chat message's text (BackEnd/CLAUDE.md "Chat", phase 2): a mention is stored as &lt;@person's Id&gt; and shown with the
    /// person's name of today; the searched text is the readable text normalized like the archive's (I, İ, ı and i are one
    /// letter); a reaction is one short emoji - no letters, digits or spaces.
    /// </summary>
    public sealed class MessageTextTests
    {
        private static readonly Guid Ayse = Guid.Parse("11111111-1111-1111-1111-111111111111");
        private static readonly Guid Can = Guid.Parse("22222222-2222-2222-2222-222222222222");
        private static readonly Dictionary<Guid, string> Names = new() { [Ayse] = "Ayşe Kaya", [Can] = "Can Demir" };

        [Fact]
        public void Each_mentioned_person_is_found_once_by_their_id()
        {
            var mentions = MessageText.MentionsOf($"<@{Ayse}> and <@{Can}>, again <@{Ayse}>");
            Assert.Equal(2, mentions.Count);
            Assert.Contains(Ayse, mentions);
            Assert.Contains(Can, mentions);
        }

        [Fact]
        public void Text_that_only_looks_like_a_mention_is_not_one() =>
            Assert.Empty(MessageText.MentionsOf("<@Ayşe> <@1234> @Can <11111111-1111-1111-1111-111111111111>"));

        [Fact]
        public void A_mention_reads_with_the_persons_name_of_today() =>
            Assert.Equal("Hello @Ayşe Kaya!", MessageText.PlainOf($"Hello <@{Ayse}>!", Names));

        [Fact]
        public void A_mention_of_someone_unknown_reads_as_unknown() =>
            Assert.Equal("Hi @Unknown", MessageText.PlainOf($"Hi <@{Guid.NewGuid()}>", Names));

        [Fact]
        public void The_searched_text_is_the_readable_text_normalized()
        {
            var text = MessageText.SearchTextOf($"İzmir toplantısı <@{Ayse}> IŞIK", Names);
            Assert.Equal(SearchText.Normalize($"İzmir toplantısı @Ayşe Kaya IŞIK"), text);
            Assert.Equal("izmir toplantisi @ayşe kaya işik", text);
        }

        [Fact]
        public void An_empty_message_has_no_searched_text() =>
            Assert.Null(MessageText.SearchTextOf("   ", Names));

        [Theory]
        [InlineData("👍", "👍")]
        [InlineData("  🎉 ", "🎉")]
        [InlineData("❤️", "❤️")]
        public void A_reaction_is_one_short_emoji_kept_trimmed(string given, string kept) =>
            Assert.Equal(kept, MessageText.EmojiOf(given));

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("ok")]
        [InlineData("a👍")]
        [InlineData("👍 👍")]
        [InlineData("7")]
        public void Anything_else_is_not_a_reaction(string? given) =>
            Assert.Null(MessageText.EmojiOf(given));

        [Fact]
        public void A_long_run_of_emoji_is_not_a_reaction() =>
            Assert.Null(MessageText.EmojiOf(string.Concat(Enumerable.Repeat("🎉", 20))));

        [Fact]
        public void The_palette_offered_everywhere_is_eight_emoji_each_a_valid_reaction()
        {
            Assert.Equal(8, MessageText.Palette.Count);
            Assert.All(MessageText.Palette, emoji => Assert.Equal(emoji, MessageText.EmojiOf(emoji)));
        }
    }

    /// <summary>The one normalization of search (BackEnd/CLAUDE.md "Search"): I, İ, ı and i are one letter, lower case, trimmed.</summary>
    public sealed class SearchTextTests
    {
        [Theory]
        [InlineData("İstanbul")]
        [InlineData("ISTANBUL")]
        [InlineData("ıstanbul")]
        [InlineData("istanbul")]
        [InlineData("  Istanbul ")]
        public void The_four_is_of_turkish_and_english_are_one_letter(string written) =>
            Assert.Equal("istanbul", SearchText.Normalize(written));

        [Fact]
        public void Other_accents_are_left_to_the_full_text_index() =>
            Assert.Equal("şükrü çağri", SearchText.Normalize("ŞÜKRÜ Çağrı"));
    }
}
