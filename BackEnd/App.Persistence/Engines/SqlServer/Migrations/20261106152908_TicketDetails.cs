using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.SqlServer.Migrations
{
    /// <summary>
    /// Ticket details (2026-11-06, the work tracking plan's P3): a ticket's resolution (TicketResolutions, the company's list), start
    /// day, flag, the time remaining as a person says it and its environment (rich text); a project's versions
    /// (ProjectVersions; a ticket's fix and affected versions in ProjectTicketVersions) and components (ProjectComponents,
    /// ProjectTicketComponents); votes, links to web pages and reactions to comments.
    /// Customer data impact: four resolutions are added (Done, Won't do, Duplicate, Cannot reproduce); every ticket in a Done
    /// status gets the resolution Done, as a ticket entering a Done status gets it from now on. Nothing else changes.
    /// </summary>
    public partial class TicketDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Environment",
                table: "ProjectTickets",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsFlagged",
                table: "ProjectTickets",
                type: "bit",
                nullable: false,
                defaultValueSql: "0")
                .Annotation("Relational:DefaultConstraintName", "DF_ProjTickets_IsFlagged");

            migrationBuilder.AddColumn<int>(
                name: "RemainingMinutes",
                table: "ProjectTickets",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartDate",
                table: "ProjectTickets",
                type: "datetime2(0)",
                precision: 0,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TicketResolutionId",
                table: "ProjectTickets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProjectComponents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjComponents_Id"),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    LeadUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValueSql: "0")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjComponents_IsDeleted"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjComponents_CreatedAt"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectComponents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjComponents_Lead",
                        column: x => x.LeadUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjComponents_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketCommentReactions",
                columns: table => new
                {
                    ProjectTicketCommentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Emoji = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, collation: "Latin1_General_BIN2"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTicketCommentReactions_CreatedAt")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketCommentReactions", x => new { x.ProjectTicketCommentId, x.UserId, x.Emoji });
                    table.ForeignKey(
                        name: "FK_ProjTicketCommentReactions_Comment",
                        column: x => x.ProjectTicketCommentId,
                        principalTable: "ProjectTicketComments",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketCommentReactions_User",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketVotes",
                columns: table => new
                {
                    ProjectTicketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTicketVotes_CreatedAt")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketVotes", x => new { x.ProjectTicketId, x.UserId });
                    table.ForeignKey(
                        name: "FK_ProjTicketVotes_Ticket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketVotes_User",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketWebLinks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTicketWebLinks_Id"),
                    ProjectTicketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Url = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTicketWebLinks_CreatedAt")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketWebLinks", x => x.Id);
                    table.CheckConstraint("CK_ProjTicketWebLinks_Url", "[Url] LIKE N'http://%' OR [Url] LIKE N'https://%'");
                    table.ForeignKey(
                        name: "FK_ProjTicketWebLinks_Actor",
                        column: x => x.ActorId,
                        principalTable: "Actors",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketWebLinks_Ticket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjVersions_Id"),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    StartDate = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    ReleaseDate = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    IsReleased = table.Column<bool>(type: "bit", nullable: false, defaultValueSql: "0")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjVersions_IsReleased"),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false, defaultValueSql: "0")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjVersions_IsArchived"),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValueSql: "0")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjVersions_SortOrder"),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValueSql: "0")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjVersions_IsDeleted"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjVersions_CreatedAt"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectVersions", x => x.Id);
                    table.CheckConstraint("CK_ProjVersions_Dates", "[ReleaseDate] >= [StartDate]");
                    table.ForeignKey(
                        name: "FK_ProjVersions_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketResolutions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()")
                        .Annotation("Relational:DefaultConstraintName", "DF_TicketResolutions_Id"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValueSql: "0")
                        .Annotation("Relational:DefaultConstraintName", "DF_TicketResolutions_SortOrder"),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValueSql: "0")
                        .Annotation("Relational:DefaultConstraintName", "DF_TicketResolutions_IsDeleted"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_TicketResolutions_CreatedAt"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketResolutions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketComponents",
                columns: table => new
                {
                    ProjectTicketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectComponentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTicketComponents_CreatedAt")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketComponents", x => new { x.ProjectTicketId, x.ProjectComponentId });
                    table.ForeignKey(
                        name: "FK_ProjTicketComponents_Component",
                        column: x => x.ProjectComponentId,
                        principalTable: "ProjectComponents",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketComponents_Ticket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketVersions",
                columns: table => new
                {
                    ProjectTicketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                        .Annotation("Relational:DefaultConstraintName", "DF_ProjTicketVersions_CreatedAt")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketVersions", x => new { x.ProjectTicketId, x.ProjectVersionId, x.Kind });
                    table.CheckConstraint("CK_ProjTicketVersions_Kind", "[Kind] IN (N'Fix', N'Affects')");
                    table.ForeignKey(
                        name: "FK_ProjTicketVersions_Ticket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketVersions_Version",
                        column: x => x.ProjectVersionId,
                        principalTable: "ProjectVersions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProjTickets_Resolution",
                table: "ProjectTickets",
                column: "TicketResolutionId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProjTickets_Remaining",
                table: "ProjectTickets",
                sql: "[RemainingMinutes] >= 0");

            migrationBuilder.CreateIndex(
                name: "UQ_ProjComponents_ActiveName",
                table: "ProjectComponents",
                columns: new[] { "ProjectId", "Name" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_ProjTicketComponents_Component",
                table: "ProjectTicketComponents",
                column: "ProjectComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjTicketVersions_Version",
                table: "ProjectTicketVersions",
                column: "ProjectVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjTicketVotes_User",
                table: "ProjectTicketVotes",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjTicketWebLinks_Ticket",
                table: "ProjectTicketWebLinks",
                column: "ProjectTicketId");

            migrationBuilder.CreateIndex(
                name: "UQ_ProjVersions_ActiveName",
                table: "ProjectVersions",
                columns: new[] { "ProjectId", "Name" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "UQ_TicketResolutions_ActiveName",
                table: "TicketResolutions",
                column: "Name",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.AddForeignKey(
                name: "FK_ProjTickets_Resolution",
                table: "ProjectTickets",
                column: "TicketResolutionId",
                principalTable: "TicketResolutions",
                principalColumn: "Id");

            // The company's first resolutions, and the one every ticket that is done now has (hand-written: rows the database starts with).
            migrationBuilder.Sql("""
INSERT INTO [TicketResolutions] ([Id], [Name], [Description], [SortOrder]) VALUES
    ('8d1f6e50-9a4b-4c5d-8e6f-2a3b4c5d6e01', N'Done', N'The work is done.', 1),
    ('8d1f6e50-9a4b-4c5d-8e6f-2a3b4c5d6e02', N'Won''t do', N'It will not be done.', 2),
    ('8d1f6e50-9a4b-4c5d-8e6f-2a3b4c5d6e03', N'Duplicate', N'Another ticket says the same.', 3),
    ('8d1f6e50-9a4b-4c5d-8e6f-2a3b4c5d6e04', N'Cannot reproduce', N'It did not happen again.', 4);
""");
            migrationBuilder.Sql("UPDATE [ProjectTickets] SET [TicketResolutionId] = '8d1f6e50-9a4b-4c5d-8e6f-2a3b4c5d6e01' WHERE [TicketStatusId] IN (SELECT [Id] FROM [TicketStatuses] WHERE [Category] = 'Done');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProjTickets_Resolution",
                table: "ProjectTickets");

            migrationBuilder.DropTable(
                name: "ProjectTicketCommentReactions");

            migrationBuilder.DropTable(
                name: "ProjectTicketComponents");

            migrationBuilder.DropTable(
                name: "ProjectTicketVersions");

            migrationBuilder.DropTable(
                name: "ProjectTicketVotes");

            migrationBuilder.DropTable(
                name: "ProjectTicketWebLinks");

            migrationBuilder.DropTable(
                name: "TicketResolutions");

            migrationBuilder.DropTable(
                name: "ProjectComponents");

            migrationBuilder.DropTable(
                name: "ProjectVersions");

            migrationBuilder.DropIndex(
                name: "IX_ProjTickets_Resolution",
                table: "ProjectTickets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ProjTickets_Remaining",
                table: "ProjectTickets");

            migrationBuilder.DropColumn(
                name: "Environment",
                table: "ProjectTickets");

            migrationBuilder.DropColumn(
                name: "IsFlagged",
                table: "ProjectTickets")
                .Annotation("Relational:DefaultConstraintName", "DF_ProjTickets_IsFlagged");

            migrationBuilder.DropColumn(
                name: "RemainingMinutes",
                table: "ProjectTickets");

            migrationBuilder.DropColumn(
                name: "StartDate",
                table: "ProjectTickets");

            migrationBuilder.DropColumn(
                name: "TicketResolutionId",
                table: "ProjectTickets");
        }
    }
}
