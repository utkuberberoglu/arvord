using App.Application.Features.Projects;

namespace App.Tests.Rules
{
    /// <summary>
    /// A ticket's key (BackEnd/CLAUDE.md "Ticket tracking", TicketKeys): the project's code and the ticket's number, "ERP-12";
    /// a project code is 1 to 10 letters or digits starting with a letter, kept trimmed and in capitals, never with "-".
    /// </summary>
    public sealed class TicketKeyTests
    {
        [Fact]
        public void The_key_is_the_code_a_dash_and_the_number() =>
            Assert.Equal("ERP-12", TicketKeys.Of("ERP", 12));

        [Theory]
        [InlineData("ERP-12", "ERP", 12)]
        [InlineData("MD2-5", "MD2", 5)]
        [InlineData("  OPS-1  ", "OPS", 1)]
        public void A_key_is_read_back_into_its_code_and_number(string key, string code, int number)
        {
            Assert.True(TicketKeys.TryParse(key, out var readCode, out var readNumber));
            Assert.Equal(code, readCode);
            Assert.Equal(number, readNumber);
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("ERP")]
        [InlineData("ERP-")]
        [InlineData("-12")]
        [InlineData("ERP-0")]
        [InlineData("ERP--3x")]
        [InlineData("ERP-x")]
        [InlineData("ERP-1.5")]
        [InlineData("ERP- 4")]
        public void Text_that_is_not_a_key_is_not_read_as_one(string? text) =>
            Assert.False(TicketKeys.TryParse(text, out _, out _));

        [Fact]
        public void A_code_is_kept_trimmed_and_in_capitals() =>
            Assert.Equal("ERP", TicketKeys.NormalizeCode("  erp "));

        [Theory]
        [InlineData("E")]
        [InlineData("ERP")]
        [InlineData("A123456789")]
        public void A_code_of_one_to_ten_letters_or_digits_starting_with_a_letter_is_taken(string code) =>
            Assert.Null(TicketKeys.CodeProblem(code));

        [Theory]
        [InlineData("")]
        [InlineData("1ERP")]
        [InlineData("ER-P")]
        [InlineData("ER P")]
        [InlineData("ABCDEFGHIJK")]
        [InlineData("erp")]
        public void Any_other_code_is_refused_with_a_reason(string code) =>
            Assert.False(string.IsNullOrWhiteSpace(TicketKeys.CodeProblem(code)));
    }
}
