using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// Words find tickets (2026-11-06, the work tracker at full parity): ProjectTickets.SearchText and
    /// ProjectTicketComments.SearchText, read by the full-text indexes the API makes at start (EnsureSearch).
    /// Customer data impact: none is changed; every ticket's and comment's search text is filled from its title,
    /// description and body (a mention stays as it is written until the text is next changed).
    /// </summary>
    public partial class TicketSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SearchText",
                table: "ProjectTickets",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SearchText",
                table: "ProjectTicketComments",
                type: "nvarchar(max)",
                nullable: true);

            // The texts there are, as TicketSearchText makes them (SearchText.Normalize: the Turkish I's as i, lower case).
            migrationBuilder.Sql("UPDATE dbo.ProjectTickets SET SearchText = NULLIF(LOWER(LTRIM(RTRIM(REPLACE(REPLACE(REPLACE(CONCAT(Title, N' ', Description), N'İ', N'i'), N'I', N'i'), N'ı', N'i')))), N'')");
            migrationBuilder.Sql("UPDATE dbo.ProjectTicketComments SET SearchText = NULLIF(LOWER(LTRIM(RTRIM(REPLACE(REPLACE(REPLACE(Body, N'İ', N'i'), N'I', N'i'), N'ı', N'i')))), N'')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SearchText",
                table: "ProjectTickets");

            migrationBuilder.DropColumn(
                name: "SearchText",
                table: "ProjectTicketComments");
        }
    }
}
