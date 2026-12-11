using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Engines.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class Baseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The request numbers (WorkflowInstances.RequestNumber's default): before the table that uses it.
            migrationBuilder.Sql(@"CREATE SEQUENCE ""RequestNumbers"" AS bigint START WITH 1 INCREMENT BY 1 NO CYCLE;");

            migrationBuilder.EnsureSchema(
                name: "process");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:ci", "und-u-ks-level2,und-u-ks-level2,icu,False");

            migrationBuilder.CreateTable(
                name: "Actors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ActorType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Actors", x => x.Id);
                    table.CheckConstraint("CK_Actors_Type", "\"ActorType\" IN ('User', 'Timer', 'Schedule', 'Assistant')");
                });

            migrationBuilder.CreateTable(
                name: "Assignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Assignments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DataMigrations",
                schema: "process",
                columns: table => new
                {
                    TemplateWorkflowId = table.Column<Guid>(type: "uuid", nullable: false),
                    FileName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci"),
                    AppliedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataMigrations", x => new { x.TemplateWorkflowId, x.FileName });
                });

            migrationBuilder.CreateTable(
                name: "DataModels",
                schema: "process",
                columns: table => new
                {
                    ModelId = table.Column<Guid>(type: "uuid", nullable: false),
                    TableName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, collation: "ci"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataModels", x => x.ModelId);
                });

            migrationBuilder.CreateTable(
                name: "TemplateWorkflowGroups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    SortOrder = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemplateWorkflowGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TicketFields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci"),
                    DataType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketFields", x => x.Id);
                    table.CheckConstraint("CK_TicketFields_DataType", "\"DataType\" IN ('Text', 'Number', 'Date', 'Bool', 'Option', 'User')");
                });

            migrationBuilder.CreateTable(
                name: "TicketLinkTypes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    OutwardName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    InwardName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketLinkTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TicketPriorities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    SortOrder = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketPriorities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TicketStatuses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    Category = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketStatuses", x => x.Id);
                    table.CheckConstraint("CK_TicketStatuses_Category", "\"Category\" IN ('ToDo', 'InProgress', 'Done')");
                });

            migrationBuilder.CreateTable(
                name: "TicketTypes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci"),
                    SortOrder = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketTypes", x => x.Id);
                    table.CheckConstraint("CK_TicketTypes_Kind", "\"Kind\" IN ('Epic', 'Standard', 'SubTask')");
                });

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(3) without time zone", precision: 3, nullable: false),
                    TableName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, collation: "ci"),
                    RowId = table.Column<Guid>(type: "uuid", nullable: false),
                    Operation = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci"),
                    Changes = table.Column<string>(type: "text", nullable: true, collation: "ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                    table.CheckConstraint("CK_AuditLogs_Changes", "\"Changes\" IS NULL OR (\"Changes\" IS JSON)");
                    table.CheckConstraint("CK_AuditLogs_Operation", "\"Operation\" IN ('Added', 'Modified', 'Deleted')");
                    table.ForeignKey(
                        name: "FK_AuditLogs_Actor",
                        column: x => x.ActorId,
                        principalTable: "Actors",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Files",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Sha256 = table.Column<byte[]>(type: "bytea", fixedLength: true, maxLength: 32, nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    ContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    FileName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "ci"),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Files", x => x.Id);
                    table.CheckConstraint("CK_Files_Size", "\"Size\" > 0");
                    table.ForeignKey(
                        name: "FK_Files_Actor",
                        column: x => x.ActorId,
                        principalTable: "Actors",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Channels",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci"),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true, collation: "ci"),
                    Topic = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true, collation: "ci"),
                    AssignmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    ArchivedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Channels", x => x.Id);
                    table.CheckConstraint("CK_Channels_Assignment", "(\"Kind\" = 'Private' AND \"AssignmentId\" IS NOT NULL) OR (\"Kind\" <> 'Private' AND \"AssignmentId\" IS NULL)");
                    table.CheckConstraint("CK_Channels_Kind", "\"Kind\" IN ('Public', 'Private', 'Direct', 'Assistant')");
                    table.CheckConstraint("CK_Channels_Name", "(\"Kind\" IN ('Direct', 'Assistant') AND \"Name\" IS NULL) OR (\"Kind\" NOT IN ('Direct', 'Assistant') AND \"Name\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_Channels_Assignment",
                        column: x => x.AssignmentId,
                        principalTable: "Assignments",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TemplateWorkflows",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci"),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'OnDesign'", collation: "ci"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsReport = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    IsBackground = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemplateWorkflows", x => x.Id);
                    table.CheckConstraint("CK_TplWorkflows_Kind", "\"IsReport\" = FALSE OR \"IsBackground\" = FALSE");
                    table.CheckConstraint("CK_TplWorkflows_Status", "\"Status\" IN ('OnDesign', 'Active', 'Passive')");
                    table.ForeignKey(
                        name: "FK_TplWorkflows_Group",
                        column: x => x.GroupId,
                        principalTable: "TemplateWorkflowGroups",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketFieldOptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    TicketFieldId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci"),
                    SortOrder = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketFieldOptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TicketFieldOptions_Field",
                        column: x => x.TicketFieldId,
                        principalTable: "TicketFields",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ChannelMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ChannelId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Body = table.Column<string>(type: "text", nullable: false, collation: "ci"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    ParentMessageId = table.Column<Guid>(type: "uuid", nullable: true),
                    PinnedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    SearchText = table.Column<string>(type: "text", nullable: true, collation: "ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChannelMessages", x => x.Id);
                    table.CheckConstraint("CK_ChanMessages_Number", "\"Number\" > 0");
                    table.ForeignKey(
                        name: "FK_ChanMessages_Actor",
                        column: x => x.ActorId,
                        principalTable: "Actors",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ChanMessages_Channel",
                        column: x => x.ChannelId,
                        principalTable: "Channels",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ChanMessages_Parent",
                        column: x => x.ParentMessageId,
                        principalTable: "ChannelMessages",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TemplateWorkflowFields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    TemplateWorkflowId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci"),
                    DataType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci"),
                    SortOrder = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    ParentFieldId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemplateWorkflowFields", x => x.Id);
                    table.CheckConstraint("CK_TplWfFields_DataType", "\"DataType\" IN ('Text', 'Number', 'Decimal', 'Date', 'Bool', 'Table', 'Reference', 'Files')");
                    table.CheckConstraint("CK_TplWfFields_TableTopLevel", "NOT (\"DataType\" = 'Table' AND \"ParentFieldId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_TplWfFields_Parent",
                        column: x => x.ParentFieldId,
                        principalTable: "TemplateWorkflowFields",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TplWfFields_Template",
                        column: x => x.TemplateWorkflowId,
                        principalTable: "TemplateWorkflows",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TemplateWorkflowVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    TemplateWorkflowId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Content = table.Column<string>(type: "text", nullable: false, collation: "ci"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemplateWorkflowVersions", x => x.Id);
                    table.CheckConstraint("CK_TplWfVersions_Content", "(\"Content\" IS JSON)");
                    table.ForeignKey(
                        name: "FK_TplWfVersions_Template",
                        column: x => x.TemplateWorkflowId,
                        principalTable: "TemplateWorkflows",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ChannelMessageFiles",
                columns: table => new
                {
                    FileId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChannelMessageId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChannelMessageFiles", x => x.FileId);
                    table.ForeignKey(
                        name: "FK_ChanMsgFiles_File",
                        column: x => x.FileId,
                        principalTable: "Files",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ChanMsgFiles_Message",
                        column: x => x.ChannelMessageId,
                        principalTable: "ChannelMessages",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ChannelMessageVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ChannelMessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Body = table.Column<string>(type: "text", nullable: false, collation: "ci"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChannelMessageVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChanMsgVersions_Message",
                        column: x => x.ChannelMessageId,
                        principalTable: "ChannelMessages",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Meetings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ChannelMessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Meetings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Meetings_Message",
                        column: x => x.ChannelMessageId,
                        principalTable: "ChannelMessages",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MeetingParticipants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    MeetingId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    JoinedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    LeftAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MeetingParticipants", x => x.Id);
                    table.CheckConstraint("CK_MeetingParts_Left", "\"LeftAt\" IS NULL OR \"LeftAt\" >= \"JoinedAt\"");
                    table.ForeignKey(
                        name: "FK_MeetingParts_Actor",
                        column: x => x.ActorId,
                        principalTable: "Actors",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_MeetingParts_Meeting",
                        column: x => x.MeetingId,
                        principalTable: "Meetings",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Assignees",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    AssignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssigneeType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, collation: "ci"),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    PositionId = table.Column<Guid>(type: "uuid", nullable: true),
                    DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsExcluded = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Assignees", x => x.Id);
                    table.CheckConstraint("CK_Assignees_Target", "(\"AssigneeType\" = 'User' AND \"UserId\" IS NOT NULL AND \"PositionId\" IS NULL AND \"DepartmentId\" IS NULL) OR (\"AssigneeType\" = 'Position' AND \"UserId\" IS NULL AND \"PositionId\" IS NOT NULL AND \"DepartmentId\" IS NULL) OR (\"AssigneeType\" IN ('Department', 'DepartmentTree', 'DepartmentManager') AND \"UserId\" IS NULL AND \"PositionId\" IS NULL AND \"DepartmentId\" IS NOT NULL) OR (\"AssigneeType\" IN ('InitiatorManager', 'Initiator', 'Everyone') AND \"UserId\" IS NULL AND \"PositionId\" IS NULL AND \"DepartmentId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_Assignees_Assignment",
                        column: x => x.AssignmentId,
                        principalTable: "Assignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ChannelMembers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ChannelId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    LastReadNumber = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    MutedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChannelMembers", x => x.Id);
                    table.CheckConstraint("CK_ChanMembers_LastReadNumber", "\"LastReadNumber\" >= 0");
                    table.ForeignKey(
                        name: "FK_ChanMembers_Channel",
                        column: x => x.ChannelId,
                        principalTable: "Channels",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ChannelMessageMentions",
                columns: table => new
                {
                    ChannelMessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChannelMessageMentions", x => new { x.ChannelMessageId, x.UserId });
                    table.ForeignKey(
                        name: "FK_ChanMsgMentions_Message",
                        column: x => x.ChannelMessageId,
                        principalTable: "ChannelMessages",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ChannelMessageReactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ChannelMessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Emoji = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, collation: "C"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChannelMessageReactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChanMsgReactions_Message",
                        column: x => x.ChannelMessageId,
                        principalTable: "ChannelMessages",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Delegations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    FromUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartDate = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false),
                    EndDate = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Delegations", x => x.Id);
                    table.CheckConstraint("CK_Delegations_DateRange", "\"EndDate\" > \"StartDate\"");
                    table.ForeignKey(
                        name: "FK_Delegations_Assignment",
                        column: x => x.AssignmentId,
                        principalTable: "Assignments",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Departments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci"),
                    ParentDepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    ManagerUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsRoot = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Departments", x => x.Id);
                    table.CheckConstraint("CK_Departments_RootHasNoParent", "\"IsRoot\" = FALSE OR \"ParentDepartmentId\" IS NULL");
                    table.ForeignKey(
                        name: "FK_Departments_Parent",
                        column: x => x.ParentDepartmentId,
                        principalTable: "Departments",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Positions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci"),
                    DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    ManagerPositionId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Positions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Positions_Department",
                        column: x => x.DepartmentId,
                        principalTable: "Departments",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Positions_ManagerPosition",
                        column: x => x.ManagerPositionId,
                        principalTable: "Positions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false, collation: "ci"),
                    PasswordHash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci"),
                    SecurityStamp = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    AuthenticatorKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci"),
                    RecoveryCodes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true, collation: "ci"),
                    Availability = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci"),
                    FirstName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    LastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    PositionId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    PhotoFileId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.CheckConstraint("CK_Users_Availability", "\"Availability\" IN ('Busy', 'Away')");
                    table.ForeignKey(
                        name: "FK_Users_Actor",
                        column: x => x.Id,
                        principalTable: "Actors",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Users_PhotoFile",
                        column: x => x.PhotoFileId,
                        principalTable: "Files",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Users_Position",
                        column: x => x.PositionId,
                        principalTable: "Positions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "NotificationReads",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationReads", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_NotificationReads_User",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Projects",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci"),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci"),
                    LeadUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Projects", x => x.Id);
                    table.CheckConstraint("CK_Projects_Code", "\"Code\" NOT LIKE '%-%'");
                    table.ForeignKey(
                        name: "FK_Projects_LeadUser",
                        column: x => x.LeadUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SignInEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true, collation: "ci"),
                    Kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, collation: "ci"),
                    Reason = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, collation: "ci"),
                    IpAddress = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true, collation: "ci"),
                    UserAgent = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true, collation: "ci"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignInEvents", x => x.Id);
                    table.CheckConstraint("CK_SignInEvents_Kind", "\"Kind\" IN ('SignedIn', 'SignedOut', 'Failed', 'LockedOut', 'Stopped', 'Unlocked', 'PasswordSet', 'PasswordChanged', 'PasswordReset', 'TwoFactorChanged', 'TwoFactorFailed', 'SignedOutEverywhere')");
                    table.CheckConstraint("CK_SignInEvents_Reason", "(\"Kind\" = 'Failed' AND \"Reason\" IN ('WrongPassword', 'UnknownEmail', 'NoPassword', 'Removed', 'TooMany')) OR (\"Kind\" <> 'Failed' AND \"Reason\" IS NULL)");
                    table.CheckConstraint("CK_SignInEvents_Who", "(\"UserId\" IS NULL AND \"Email\" IS NOT NULL) OR (\"UserId\" IS NOT NULL AND \"Email\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_SignInEvents_User",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UserDevices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Platform = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci"),
                    Token = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false, collation: "ci"),
                    StampHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, collation: "ci"),
                    AppVersion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserDevices", x => x.Id);
                    table.CheckConstraint("CK_UserDevices_Platform", "\"Platform\" IN ('iOS', 'Android')");
                    table.ForeignKey(
                        name: "FK_UserDevices_User",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Permissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    TemplateWorkflowId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                    AssignmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permissions", x => x.Id);
                    table.CheckConstraint("CK_Permissions_OneScope", "\"TemplateWorkflowId\" IS NULL OR \"ProjectId\" IS NULL");
                    table.ForeignKey(
                        name: "FK_Permissions_Assignment",
                        column: x => x.AssignmentId,
                        principalTable: "Assignments",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Permissions_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Permissions_TemplateWorkflow",
                        column: x => x.TemplateWorkflowId,
                        principalTable: "TemplateWorkflows",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProjectBoardColumns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    SortOrder = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectBoardColumns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjBoardColumns_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectFormerCodes",
                columns: table => new
                {
                    Code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci"),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectFormerCodes", x => x.Code);
                    table.ForeignKey(
                        name: "FK_ProjFormerCodes_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectLabels",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectLabels", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjLabels_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectSprints",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci"),
                    Goal = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci"),
                    EndDate = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    StartedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectSprints", x => x.Id);
                    table.CheckConstraint("CK_ProjSprints_CompletedAfterStart", "\"CompletedAt\" >= \"StartedAt\"");
                    table.CheckConstraint("CK_ProjSprints_CompletedStarted", "\"CompletedAt\" IS NULL OR \"StartedAt\" IS NOT NULL");
                    table.CheckConstraint("CK_ProjSprints_StartedHasEnd", "\"StartedAt\" IS NULL OR \"EndDate\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ProjSprints_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketWorkflows",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci"),
                    InitialStatusId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketWorkflows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TicketWorkflows_InitialStatus",
                        column: x => x.InitialStatusId,
                        principalTable: "TicketStatuses",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TicketWorkflows_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectBoardColumnStatuses",
                columns: table => new
                {
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketStatusId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectBoardColumnId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectBoardColumnStatuses", x => new { x.ProjectId, x.TicketStatusId });
                    table.ForeignKey(
                        name: "FK_ProjBoardColumnStatuses_Status",
                        column: x => x.TicketStatusId,
                        principalTable: "TicketStatuses",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTickets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    TicketTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketPriorityId = table.Column<Guid>(type: "uuid", nullable: true),
                    TicketStatusId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, collation: "ci"),
                    Description = table.Column<string>(type: "text", nullable: true, collation: "ci"),
                    ParentTicketId = table.Column<Guid>(type: "uuid", nullable: true),
                    DueDate = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    ReporterUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    ProjectSprintId = table.Column<Guid>(type: "uuid", nullable: true),
                    BacklogRank = table.Column<long>(type: "bigint", nullable: true),
                    StoryPoints = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    EstimateMinutes = table.Column<int>(type: "integer", nullable: true),
                    WatchAssignmentId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTickets", x => x.Id);
                    table.CheckConstraint("CK_ProjTickets_NotOwnParent", "\"ParentTicketId\" <> \"Id\"");
                    table.CheckConstraint("CK_ProjTickets_Number", "\"Number\" > 0");
                    table.ForeignKey(
                        name: "FK_ProjTickets_Owner",
                        column: x => x.OwnerUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTickets_Parent",
                        column: x => x.ParentTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTickets_Priority",
                        column: x => x.TicketPriorityId,
                        principalTable: "TicketPriorities",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTickets_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTickets_Reporter",
                        column: x => x.ReporterUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTickets_Status",
                        column: x => x.TicketStatusId,
                        principalTable: "TicketStatuses",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTickets_Type",
                        column: x => x.TicketTypeId,
                        principalTable: "TicketTypes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTickets_WatchAssignment",
                        column: x => x.WatchAssignmentId,
                        principalTable: "Assignments",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketTypes",
                columns: table => new
                {
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketWorkflowId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketTypes", x => new { x.ProjectId, x.TicketTypeId });
                    table.ForeignKey(
                        name: "FK_ProjTicketTypes_Project",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketTypes_Type",
                        column: x => x.TicketTypeId,
                        principalTable: "TicketTypes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketWorkflowTransitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    TicketWorkflowId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    FromStatusId = table.Column<Guid>(type: "uuid", nullable: true),
                    ToStatusId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketWorkflowTransitions", x => x.Id);
                    table.CheckConstraint("CK_TicketWfTransitions_NoSelfLoop", "\"FromStatusId\" <> \"ToStatusId\"");
                    table.ForeignKey(
                        name: "FK_TicketWfTransitions_FromStatus",
                        column: x => x.FromStatusId,
                        principalTable: "TicketStatuses",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TicketWfTransitions_ToStatus",
                        column: x => x.ToStatusId,
                        principalTable: "TicketStatuses",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TicketWfTransitions_Workflow",
                        column: x => x.TicketWorkflowId,
                        principalTable: "TicketWorkflows",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketChanges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ProjectTicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    OldStatusId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketChanges", x => x.Id);
                    table.CheckConstraint("CK_ProjTicketChanges_Number", "\"Number\" > 0");
                    table.ForeignKey(
                        name: "FK_ProjTicketChanges_Actor",
                        column: x => x.ActorId,
                        principalTable: "Actors",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketChanges_OldStatus",
                        column: x => x.OldStatusId,
                        principalTable: "TicketStatuses",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketChanges_Ticket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketComments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ProjectTicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Body = table.Column<string>(type: "text", nullable: false, collation: "ci"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketComments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjTicketComments_Actor",
                        column: x => x.ActorId,
                        principalTable: "Actors",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketComments_Ticket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketFieldValues",
                columns: table => new
                {
                    ProjectTicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketFieldId = table.Column<Guid>(type: "uuid", nullable: false),
                    TextValue = table.Column<string>(type: "text", nullable: true, collation: "ci"),
                    NumberValue = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    DateValue = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    BoolValue = table.Column<bool>(type: "boolean", nullable: true),
                    TicketFieldOptionId = table.Column<Guid>(type: "uuid", nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketFieldValues", x => new { x.ProjectTicketId, x.TicketFieldId });
                    table.CheckConstraint("CK_ProjTicketFieldValues_OneValue", "CASE WHEN \"TextValue\" IS NULL THEN 0 ELSE 1 END + CASE WHEN \"NumberValue\" IS NULL THEN 0 ELSE 1 END + CASE WHEN \"DateValue\" IS NULL THEN 0 ELSE 1 END + CASE WHEN \"BoolValue\" IS NULL THEN 0 ELSE 1 END + CASE WHEN \"TicketFieldOptionId\" IS NULL THEN 0 ELSE 1 END + CASE WHEN \"UserId\" IS NULL THEN 0 ELSE 1 END = 1");
                    table.ForeignKey(
                        name: "FK_ProjTicketFieldValues_Field",
                        column: x => x.TicketFieldId,
                        principalTable: "TicketFields",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketFieldValues_Ticket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketFieldValues_User",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketFiles",
                columns: table => new
                {
                    FileId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectTicketId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketFiles", x => x.FileId);
                    table.ForeignKey(
                        name: "FK_ProjTicketFiles_File",
                        column: x => x.FileId,
                        principalTable: "Files",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketFiles_Ticket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketLabels",
                columns: table => new
                {
                    ProjectTicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectLabelId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketLabels", x => new { x.ProjectTicketId, x.ProjectLabelId });
                    table.ForeignKey(
                        name: "FK_ProjTicketLabels_Label",
                        column: x => x.ProjectLabelId,
                        principalTable: "ProjectLabels",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketLabels_Ticket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketLinks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    SourceTicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetTicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketLinkTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketLinks", x => x.Id);
                    table.CheckConstraint("CK_ProjTicketLinks_NotSelf", "\"SourceTicketId\" <> \"TargetTicketId\"");
                    table.ForeignKey(
                        name: "FK_ProjTicketLinks_Actor",
                        column: x => x.ActorId,
                        principalTable: "Actors",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketLinks_Source",
                        column: x => x.SourceTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketLinks_Target",
                        column: x => x.TargetTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketLinks_Type",
                        column: x => x.TicketLinkTypeId,
                        principalTable: "TicketLinkTypes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketWorklogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ProjectTicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false),
                    Minutes = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketWorklogs", x => x.Id);
                    table.CheckConstraint("CK_ProjTicketWorklogs_Minutes", "\"Minutes\" > 0");
                    table.ForeignKey(
                        name: "FK_ProjTicketWorklogs_Ticket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketWorklogs_User",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketTypeFields",
                columns: table => new
                {
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketFieldId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsRequired = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    SortOrder = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketTypeFields", x => new { x.ProjectId, x.TicketTypeId, x.TicketFieldId });
                    table.ForeignKey(
                        name: "FK_ProjTicketTypeFields_Field",
                        column: x => x.TicketFieldId,
                        principalTable: "TicketFields",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketTypeFields_ProjectType",
                        columns: x => new { x.ProjectId, x.TicketTypeId },
                        principalTable: "ProjectTicketTypes",
                        principalColumns: new[] { "ProjectId", "TicketTypeId" });
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketChangeItems",
                columns: table => new
                {
                    ProjectTicketChangeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Field = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, collation: "ci"),
                    OldValue = table.Column<string>(type: "text", nullable: true, collation: "ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketChangeItems", x => new { x.ProjectTicketChangeId, x.Field });
                    table.ForeignKey(
                        name: "FK_ProjTicketChangeItems_Change",
                        column: x => x.ProjectTicketChangeId,
                        principalTable: "ProjectTicketChanges",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ProjectTicketMentions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ProjectTicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectTicketCommentId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProjectTicketChangeId = table.Column<Guid>(type: "uuid", nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTicketMentions", x => x.Id);
                    table.CheckConstraint("CK_ProjTicketMentions_Place", "\"ProjectTicketCommentId\" IS NULL OR \"ProjectTicketChangeId\" IS NULL");
                    table.ForeignKey(
                        name: "FK_ProjTicketMentions_Change",
                        column: x => x.ProjectTicketChangeId,
                        principalTable: "ProjectTicketChanges",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketMentions_Comment",
                        column: x => x.ProjectTicketCommentId,
                        principalTable: "ProjectTicketComments",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketMentions_Ticket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProjTicketMentions_User",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TemplateWorkflowRelations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ParentTemplateWorkflowStepId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChildTemplateWorkflowId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemplateWorkflowRelations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TplWfRelations_ChildWorkflow",
                        column: x => x.ChildTemplateWorkflowId,
                        principalTable: "TemplateWorkflows",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TemplateWorkflowSchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TemplateWorkflowStepActionId = table.Column<Guid>(type: "uuid", nullable: false),
                    OnBehalfOfUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Repeat = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci"),
                    StartsAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false),
                    Problem = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true, collation: "ci"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemplateWorkflowSchedules", x => x.Id);
                    table.CheckConstraint("CK_TplWfSchedules_Repeat", "\"Repeat\" IN ('Once', 'Daily', 'Weekly', 'Monthly')");
                    table.ForeignKey(
                        name: "FK_TplWfSchedules_Actor",
                        column: x => x.Id,
                        principalTable: "Actors",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TplWfSchedules_User",
                        column: x => x.OnBehalfOfUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TemplateWorkflowStepActions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    TemplateWorkflowStepId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActionName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci"),
                    SortOrder = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    HideOnFirstVisit = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    HideOnRevisit = table.Column<bool>(type: "boolean", nullable: false, defaultValueSql: "FALSE"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemplateWorkflowStepActions", x => x.Id);
                    table.CheckConstraint("CK_TplWfStepActs_Visible", "NOT (\"HideOnFirstVisit\" = TRUE AND \"HideOnRevisit\" = TRUE)");
                });

            migrationBuilder.CreateTable(
                name: "TemplateWorkflowSteps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    TemplateWorkflowId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci"),
                    StepType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci"),
                    SortOrder = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "0"),
                    TimerMinutes = table.Column<int>(type: "integer", nullable: true),
                    TimerActionId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    AssignmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    WatchAssignmentId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemplateWorkflowSteps", x => x.Id);
                    table.CheckConstraint("CK_TplWfSteps_StepType", "\"StepType\" IN ('Start', 'Task', 'Condition')");
                    table.CheckConstraint("CK_TplWfSteps_Timer", "(\"TimerMinutes\" IS NULL AND \"TimerActionId\" IS NULL) OR (\"TimerMinutes\" > 0 AND \"TimerActionId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_TplWfSteps_Assignment",
                        column: x => x.AssignmentId,
                        principalTable: "Assignments",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TplWfSteps_Template",
                        column: x => x.TemplateWorkflowId,
                        principalTable: "TemplateWorkflows",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TplWfSteps_TimerAction",
                        column: x => x.TimerActionId,
                        principalTable: "TemplateWorkflowStepActions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TplWfSteps_WatchAssignment",
                        column: x => x.WatchAssignmentId,
                        principalTable: "Assignments",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WorkflowStepActions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    TemplateWorkflowStepActionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowStepActions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WfStepActions_Actor",
                        column: x => x.ActorId,
                        principalTable: "Actors",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WfStepActions_TemplateAction",
                        column: x => x.TemplateWorkflowStepActionId,
                        principalTable: "TemplateWorkflowStepActions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TemplateWorkflowStepFields",
                columns: table => new
                {
                    TemplateWorkflowStepId = table.Column<Guid>(type: "uuid", nullable: false),
                    TemplateWorkflowFieldId = table.Column<Guid>(type: "uuid", nullable: false),
                    Mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemplateWorkflowStepFields", x => new { x.TemplateWorkflowStepId, x.TemplateWorkflowFieldId });
                    table.CheckConstraint("CK_TplWfStepFields_Mode", "\"Mode\" IN ('ReadOnly', 'Editable', 'Required')");
                    table.ForeignKey(
                        name: "FK_TplWfStepFields_Field",
                        column: x => x.TemplateWorkflowFieldId,
                        principalTable: "TemplateWorkflowFields",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TplWfStepFields_Step",
                        column: x => x.TemplateWorkflowStepId,
                        principalTable: "TemplateWorkflowSteps",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TemplateWorkflowTransitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    FromStepId = table.Column<Guid>(type: "uuid", nullable: false),
                    ToStepId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    TemplateWorkflowStepActionId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TemplateWorkflowTransitions", x => x.Id);
                    table.CheckConstraint("CK_TplWfTransitions_NoSelfLoop", "\"FromStepId\" <> \"ToStepId\"");
                    table.ForeignKey(
                        name: "FK_TplWfTransitions_Action",
                        column: x => x.TemplateWorkflowStepActionId,
                        principalTable: "TemplateWorkflowStepActions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TplWfTransitions_FromStep",
                        column: x => x.FromStepId,
                        principalTable: "TemplateWorkflowSteps",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TplWfTransitions_ToStep",
                        column: x => x.ToStepId,
                        principalTable: "TemplateWorkflowSteps",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WorkflowInstances",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    RequestNumber = table.Column<long>(type: "bigint", nullable: false, defaultValueSql: "nextval('\"RequestNumbers\"')"),
                    TemplateWorkflowId = table.Column<Guid>(type: "uuid", nullable: false),
                    InitiatorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'Running'", collation: "ci"),
                    FormData = table.Column<string>(type: "text", nullable: true, collation: "ci"),
                    StartedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    CompletedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    TemplateWorkflowVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                    ParentWorkflowStepId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProjectTicketId = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowInstances", x => x.Id);
                    table.CheckConstraint("CK_WfInstances_FormData", "\"FormData\" IS NULL OR (\"FormData\" IS JSON)");
                    table.CheckConstraint("CK_WfInstances_Status", "\"Status\" IN ('Running', 'Completed', 'Cancelled')");
                    table.ForeignKey(
                        name: "FK_WfInstances_Initiator",
                        column: x => x.InitiatorUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WfInstances_ProjectTicket",
                        column: x => x.ProjectTicketId,
                        principalTable: "ProjectTickets",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WfInstances_Template",
                        column: x => x.TemplateWorkflowId,
                        principalTable: "TemplateWorkflows",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WfInstances_Version",
                        column: x => x.TemplateWorkflowVersionId,
                        principalTable: "TemplateWorkflowVersions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WorkflowSteps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    WorkflowInstanceId = table.Column<Guid>(type: "uuid", nullable: false),
                    TemplateWorkflowStepId = table.Column<Guid>(type: "uuid", nullable: false),
                    TemplateWorkflowTransitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    TimerProblem = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true, collation: "ci"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    WorkflowStepActionId = table.Column<Guid>(type: "uuid", nullable: true),
                    FieldValues = table.Column<string>(type: "text", nullable: true, collation: "ci"),
                    SearchText = table.Column<string>(type: "text", nullable: true, collation: "ci"),
                    DelegationAssignmentId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowSteps", x => x.Id);
                    table.CheckConstraint("CK_WfSteps_FieldValues", "\"FieldValues\" IS NULL OR (\"FieldValues\" IS JSON)");
                    table.ForeignKey(
                        name: "FK_WfSteps_Action",
                        column: x => x.WorkflowStepActionId,
                        principalTable: "WorkflowStepActions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WfSteps_DelegationAssignment",
                        column: x => x.DelegationAssignmentId,
                        principalTable: "Assignments",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WfSteps_Instance",
                        column: x => x.WorkflowInstanceId,
                        principalTable: "WorkflowInstances",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WfSteps_TemplateStep",
                        column: x => x.TemplateWorkflowStepId,
                        principalTable: "TemplateWorkflowSteps",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WfSteps_Transition",
                        column: x => x.TemplateWorkflowTransitionId,
                        principalTable: "TemplateWorkflowTransitions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "UQ_Actors_OneTimer",
                table: "Actors",
                column: "ActorType",
                unique: true,
                filter: "\"ActorType\" = 'Timer'");

            migrationBuilder.CreateIndex(
                name: "IX_Assignees_User",
                table: "Assignees",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UQ_Assignees_Target",
                table: "Assignees",
                columns: new[] { "AssignmentId", "AssigneeType", "UserId", "PositionId", "DepartmentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Actor",
                table: "AuditLogs",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CreatedAt",
                table: "AuditLogs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Row",
                table: "AuditLogs",
                columns: new[] { "TableName", "RowId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChanMembers_User",
                table: "ChannelMembers",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UQ_ChanMembers_User",
                table: "ChannelMembers",
                columns: new[] { "ChannelId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChanMsgFiles_Message",
                table: "ChannelMessageFiles",
                column: "ChannelMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_ChanMsgMentions_User",
                table: "ChannelMessageMentions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UQ_ChanMsgReactions_Emoji",
                table: "ChannelMessageReactions",
                columns: new[] { "ChannelMessageId", "UserId", "Emoji" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChanMessages_Parent",
                table: "ChannelMessages",
                column: "ParentMessageId",
                filter: "\"ParentMessageId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UQ_ChanMessages_Number",
                table: "ChannelMessages",
                columns: new[] { "ChannelId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChanMsgVersions_Message",
                table: "ChannelMessageVersions",
                column: "ChannelMessageId");

            migrationBuilder.CreateIndex(
                name: "UQ_Channels_Name",
                table: "Channels",
                column: "Name",
                unique: true,
                filter: "\"Name\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UQ_DataModels_TableName",
                schema: "process",
                table: "DataModels",
                column: "TableName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Departments_ActiveName",
                table: "Departments",
                column: "Name",
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_Departments_Root",
                table: "Departments",
                column: "IsRoot",
                unique: true,
                filter: "\"IsRoot\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_Files_Sha256",
                table: "Files",
                column: "Sha256");

            migrationBuilder.CreateIndex(
                name: "IX_MeetingParts_Meeting",
                table: "MeetingParticipants",
                column: "MeetingId");

            migrationBuilder.CreateIndex(
                name: "UQ_Meetings_Message",
                table: "Meetings",
                column: "ChannelMessageId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Permissions_CodeScope",
                table: "Permissions",
                columns: new[] { "Code", "TemplateWorkflowId", "ProjectId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Positions_DepartmentId",
                table: "Positions",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "UQ_Positions_ActiveName",
                table: "Positions",
                column: "Name",
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_ProjBoardColumns_IdProject",
                table: "ProjectBoardColumns",
                columns: new[] { "Id", "ProjectId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_ProjBoardColumns_Name",
                table: "ProjectBoardColumns",
                columns: new[] { "ProjectId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjFormerCodes_Project",
                table: "ProjectFormerCodes",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "UQ_ProjLabels_ActiveName",
                table: "ProjectLabels",
                columns: new[] { "ProjectId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_Projects_ActiveName",
                table: "Projects",
                column: "Name",
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_Projects_Code",
                table: "Projects",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjSprints_Project",
                table: "ProjectSprints",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "UQ_ProjSprints_Active",
                table: "ProjectSprints",
                column: "ProjectId",
                unique: true,
                filter: "\"StartedAt\" IS NOT NULL AND \"CompletedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "UQ_ProjSprints_IdProject",
                table: "ProjectSprints",
                columns: new[] { "Id", "ProjectId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_ProjTicketChanges_Number",
                table: "ProjectTicketChanges",
                columns: new[] { "ProjectTicketId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjTicketComments_Ticket",
                table: "ProjectTicketComments",
                column: "ProjectTicketId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjTicketFiles_Ticket",
                table: "ProjectTicketFiles",
                column: "ProjectTicketId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjTicketLabels_Label",
                table: "ProjectTicketLabels",
                column: "ProjectLabelId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjTicketLinks_Target",
                table: "ProjectTicketLinks",
                column: "TargetTicketId");

            migrationBuilder.CreateIndex(
                name: "UQ_ProjTicketLinks_Link",
                table: "ProjectTicketLinks",
                columns: new[] { "SourceTicketId", "TargetTicketId", "TicketLinkTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjTicketMentions_User",
                table: "ProjectTicketMentions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjTickets_Owner",
                table: "ProjectTickets",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjTickets_Parent",
                table: "ProjectTickets",
                column: "ParentTicketId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjTickets_Sprint",
                table: "ProjectTickets",
                column: "ProjectSprintId");

            migrationBuilder.CreateIndex(
                name: "UQ_ProjTickets_Number",
                table: "ProjectTickets",
                columns: new[] { "ProjectId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjTicketWorklogs_Ticket",
                table: "ProjectTicketWorklogs",
                column: "ProjectTicketId");

            migrationBuilder.CreateIndex(
                name: "IX_SignInEvents_CreatedAt",
                table: "SignInEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SignInEvents_User",
                table: "SignInEvents",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "UQ_TplWfFields_ActiveCode",
                table: "TemplateWorkflowFields",
                columns: new[] { "TemplateWorkflowId", "ParentFieldId", "Code" },
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_TplWfGroups_Name",
                table: "TemplateWorkflowGroups",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TplWfRelations_ChildWorkflow",
                table: "TemplateWorkflowRelations",
                column: "ChildTemplateWorkflowId");

            migrationBuilder.CreateIndex(
                name: "UQ_TplWfRelations_Pair",
                table: "TemplateWorkflowRelations",
                columns: new[] { "ParentTemplateWorkflowStepId", "ChildTemplateWorkflowId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TplWorkflows_Group",
                table: "TemplateWorkflows",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "UQ_TemplateWorkflows_Name",
                table: "TemplateWorkflows",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TplWfSchedules_Action",
                table: "TemplateWorkflowSchedules",
                column: "TemplateWorkflowStepActionId");

            migrationBuilder.CreateIndex(
                name: "UQ_TplWfStepActs_StepAction",
                table: "TemplateWorkflowStepActions",
                columns: new[] { "TemplateWorkflowStepId", "ActionName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TplWfSteps_TemplateId",
                table: "TemplateWorkflowSteps",
                column: "TemplateWorkflowId");

            migrationBuilder.CreateIndex(
                name: "IX_TplWfTransitions_FromStep",
                table: "TemplateWorkflowTransitions",
                columns: new[] { "FromStepId", "TemplateWorkflowStepActionId" });

            migrationBuilder.CreateIndex(
                name: "UQ_TplWfVersions_Active",
                table: "TemplateWorkflowVersions",
                column: "TemplateWorkflowId",
                unique: true,
                filter: "\"IsActive\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "UQ_TplWfVersions_Number",
                table: "TemplateWorkflowVersions",
                columns: new[] { "TemplateWorkflowId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_TicketFieldOptions_ActiveName",
                table: "TicketFieldOptions",
                columns: new[] { "TicketFieldId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_TicketFieldOptions_FieldId",
                table: "TicketFieldOptions",
                columns: new[] { "TicketFieldId", "Id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_TicketFields_ActiveName",
                table: "TicketFields",
                column: "Name",
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_TicketLinkTypes_ActiveOutwardName",
                table: "TicketLinkTypes",
                column: "OutwardName",
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_TicketPriorities_ActiveName",
                table: "TicketPriorities",
                column: "Name",
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_TicketStatuses_ActiveName",
                table: "TicketStatuses",
                column: "Name",
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_TicketTypes_ActiveName",
                table: "TicketTypes",
                column: "Name",
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_TicketWorkflows_ActiveName",
                table: "TicketWorkflows",
                columns: new[] { "ProjectId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UQ_TicketWorkflows_IdProject",
                table: "TicketWorkflows",
                columns: new[] { "Id", "ProjectId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_TicketWfTransitions_FromName",
                table: "TicketWorkflowTransitions",
                columns: new[] { "TicketWorkflowId", "FromStatusId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_TicketWfTransitions_FromTo",
                table: "TicketWorkflowTransitions",
                columns: new[] { "TicketWorkflowId", "FromStatusId", "ToStatusId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_User",
                table: "UserDevices",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UQ_UserDevices_Token",
                table: "UserDevices",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_PhotoFile",
                table: "Users",
                column: "PhotoFileId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_PositionId",
                table: "Users",
                column: "PositionId");

            migrationBuilder.CreateIndex(
                name: "UQ_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfInstances_Initiator",
                table: "WorkflowInstances",
                column: "InitiatorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WfInstances_ParentStep",
                table: "WorkflowInstances",
                column: "ParentWorkflowStepId");

            migrationBuilder.CreateIndex(
                name: "IX_WfInstances_ProjectTicket",
                table: "WorkflowInstances",
                column: "ProjectTicketId");

            migrationBuilder.CreateIndex(
                name: "IX_WfInstances_Status",
                table: "WorkflowInstances",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_WfInstances_Version",
                table: "WorkflowInstances",
                column: "TemplateWorkflowVersionId");

            migrationBuilder.CreateIndex(
                name: "UQ_WfInstances_RequestNumber",
                table: "WorkflowInstances",
                column: "RequestNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfStepActions_Actor",
                table: "WorkflowStepActions",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_WfStepActions_TemplateAction",
                table: "WorkflowStepActions",
                column: "TemplateWorkflowStepActionId");

            migrationBuilder.CreateIndex(
                name: "IX_WfSteps_Action",
                table: "WorkflowSteps",
                column: "WorkflowStepActionId");

            migrationBuilder.CreateIndex(
                name: "IX_WfSteps_CreatedAt",
                table: "WorkflowSteps",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_WfSteps_Instance",
                table: "WorkflowSteps",
                column: "WorkflowInstanceId");

            migrationBuilder.AddForeignKey(
                name: "FK_Assignees_Department",
                table: "Assignees",
                column: "DepartmentId",
                principalTable: "Departments",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Assignees_Position",
                table: "Assignees",
                column: "PositionId",
                principalTable: "Positions",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Assignees_User",
                table: "Assignees",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_ChanMembers_User",
                table: "ChannelMembers",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_ChanMsgMentions_User",
                table: "ChannelMessageMentions",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_ChanMsgReactions_User",
                table: "ChannelMessageReactions",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Delegations_FromUser",
                table: "Delegations",
                column: "FromUserId",
                principalTable: "Users",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Departments_ManagerUser",
                table: "Departments",
                column: "ManagerUserId",
                principalTable: "Users",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TplWfRelations_ParentStep",
                table: "TemplateWorkflowRelations",
                column: "ParentTemplateWorkflowStepId",
                principalTable: "TemplateWorkflowSteps",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TplWfSchedules_Action",
                table: "TemplateWorkflowSchedules",
                column: "TemplateWorkflowStepActionId",
                principalTable: "TemplateWorkflowStepActions",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TplWfStepActs_Step",
                table: "TemplateWorkflowStepActions",
                column: "TemplateWorkflowStepId",
                principalTable: "TemplateWorkflowSteps",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_WfInstances_ParentStep",
                table: "WorkflowInstances",
                column: "ParentWorkflowStepId",
                principalTable: "WorkflowSteps",
                principalColumn: "Id");

            // What the model cannot say (Engines/BaselineSql.cs): the keys over two columns and the rows a database starts with.
            migrationBuilder.Sql(BaselineSql.CompositeKeys);
            migrationBuilder.Sql(BaselineSql.Rows);

            // Audit and sign-in entries cannot be changed (only deleted when their retention period ends).
            migrationBuilder.Sql(@"CREATE FUNCTION ""NoUpdate""() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION '%', TG_ARGV[0]; END $$;");
            migrationBuilder.Sql(@"CREATE TRIGGER ""TR_AuditLogs_NoUpdate"" BEFORE UPDATE ON ""AuditLogs"" FOR EACH ROW EXECUTE FUNCTION ""NoUpdate""('Audit log entries cannot be changed.');");
            migrationBuilder.Sql(@"CREATE TRIGGER ""TR_SignInEvents_NoUpdate"" BEFORE UPDATE ON ""SignInEvents"" FOR EACH ROW EXECUTE FUNCTION ""NoUpdate""('Sign-in events cannot be changed.');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(BaselineSql.DropCompositeKeys);

            migrationBuilder.DropForeignKey(
                name: "FK_ProjTickets_WatchAssignment",
                table: "ProjectTickets");

            migrationBuilder.DropForeignKey(
                name: "FK_TplWfSteps_Assignment",
                table: "TemplateWorkflowSteps");

            migrationBuilder.DropForeignKey(
                name: "FK_TplWfSteps_WatchAssignment",
                table: "TemplateWorkflowSteps");

            migrationBuilder.DropForeignKey(
                name: "FK_WfSteps_DelegationAssignment",
                table: "WorkflowSteps");

            migrationBuilder.DropForeignKey(
                name: "FK_Positions_Department",
                table: "Positions");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Position",
                table: "Users");

            migrationBuilder.DropForeignKey(
                name: "FK_Projects_LeadUser",
                table: "Projects");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjTickets_Owner",
                table: "ProjectTickets");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjTickets_Reporter",
                table: "ProjectTickets");

            migrationBuilder.DropForeignKey(
                name: "FK_WfInstances_Initiator",
                table: "WorkflowInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_WfStepActions_Actor",
                table: "WorkflowStepActions");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjSprints_Project",
                table: "ProjectSprints");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjTickets_Project",
                table: "ProjectTickets");

            migrationBuilder.DropForeignKey(
                name: "FK_TplWfSteps_Template",
                table: "TemplateWorkflowSteps");

            migrationBuilder.DropForeignKey(
                name: "FK_TplWfVersions_Template",
                table: "TemplateWorkflowVersions");

            migrationBuilder.DropForeignKey(
                name: "FK_WfInstances_Template",
                table: "WorkflowInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjTickets_Status",
                table: "ProjectTickets");

            migrationBuilder.DropForeignKey(
                name: "FK_WfInstances_ProjectTicket",
                table: "WorkflowInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_TplWfStepActs_Step",
                table: "TemplateWorkflowStepActions");

            migrationBuilder.DropForeignKey(
                name: "FK_TplWfTransitions_FromStep",
                table: "TemplateWorkflowTransitions");

            migrationBuilder.DropForeignKey(
                name: "FK_TplWfTransitions_ToStep",
                table: "TemplateWorkflowTransitions");

            migrationBuilder.DropForeignKey(
                name: "FK_WfSteps_TemplateStep",
                table: "WorkflowSteps");

            migrationBuilder.DropForeignKey(
                name: "FK_TplWfTransitions_Action",
                table: "TemplateWorkflowTransitions");

            migrationBuilder.DropForeignKey(
                name: "FK_WfStepActions_TemplateAction",
                table: "WorkflowStepActions");

            migrationBuilder.DropForeignKey(
                name: "FK_WfInstances_ParentStep",
                table: "WorkflowInstances");

            migrationBuilder.DropTable(
                name: "Assignees");

            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "ChannelMembers");

            migrationBuilder.DropTable(
                name: "ChannelMessageFiles");

            migrationBuilder.DropTable(
                name: "ChannelMessageMentions");

            migrationBuilder.DropTable(
                name: "ChannelMessageReactions");

            migrationBuilder.DropTable(
                name: "ChannelMessageVersions");

            migrationBuilder.DropTable(
                name: "DataMigrations",
                schema: "process");

            migrationBuilder.DropTable(
                name: "DataModels",
                schema: "process");

            migrationBuilder.DropTable(
                name: "Delegations");

            migrationBuilder.DropTable(
                name: "MeetingParticipants");

            migrationBuilder.DropTable(
                name: "NotificationReads");

            migrationBuilder.DropTable(
                name: "Permissions");

            migrationBuilder.DropTable(
                name: "ProjectBoardColumnStatuses");

            migrationBuilder.DropTable(
                name: "ProjectFormerCodes");

            migrationBuilder.DropTable(
                name: "ProjectTicketChangeItems");

            migrationBuilder.DropTable(
                name: "ProjectTicketFieldValues");

            migrationBuilder.DropTable(
                name: "ProjectTicketFiles");

            migrationBuilder.DropTable(
                name: "ProjectTicketLabels");

            migrationBuilder.DropTable(
                name: "ProjectTicketLinks");

            migrationBuilder.DropTable(
                name: "ProjectTicketMentions");

            migrationBuilder.DropTable(
                name: "ProjectTicketTypeFields");

            migrationBuilder.DropTable(
                name: "ProjectTicketWorklogs");

            migrationBuilder.DropTable(
                name: "SignInEvents");

            migrationBuilder.DropTable(
                name: "TemplateWorkflowRelations");

            migrationBuilder.DropTable(
                name: "TemplateWorkflowSchedules");

            migrationBuilder.DropTable(
                name: "TemplateWorkflowStepFields");

            migrationBuilder.DropTable(
                name: "TicketFieldOptions");

            migrationBuilder.DropTable(
                name: "TicketWorkflowTransitions");

            migrationBuilder.DropTable(
                name: "UserDevices");

            migrationBuilder.DropTable(
                name: "Meetings");

            migrationBuilder.DropTable(
                name: "ProjectBoardColumns");

            migrationBuilder.DropTable(
                name: "ProjectLabels");

            migrationBuilder.DropTable(
                name: "TicketLinkTypes");

            migrationBuilder.DropTable(
                name: "ProjectTicketChanges");

            migrationBuilder.DropTable(
                name: "ProjectTicketComments");

            migrationBuilder.DropTable(
                name: "ProjectTicketTypes");

            migrationBuilder.DropTable(
                name: "TemplateWorkflowFields");

            migrationBuilder.DropTable(
                name: "TicketFields");

            migrationBuilder.DropTable(
                name: "ChannelMessages");

            migrationBuilder.DropTable(
                name: "TicketWorkflows");

            migrationBuilder.DropTable(
                name: "Channels");

            migrationBuilder.DropTable(
                name: "Assignments");

            migrationBuilder.DropTable(
                name: "Departments");

            migrationBuilder.DropTable(
                name: "Positions");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "Files");

            migrationBuilder.DropTable(
                name: "Actors");

            migrationBuilder.DropTable(
                name: "Projects");

            migrationBuilder.DropTable(
                name: "TemplateWorkflows");

            migrationBuilder.DropTable(
                name: "TemplateWorkflowGroups");

            migrationBuilder.DropTable(
                name: "TicketStatuses");

            migrationBuilder.DropTable(
                name: "ProjectTickets");

            migrationBuilder.DropTable(
                name: "TicketPriorities");

            migrationBuilder.DropTable(
                name: "ProjectSprints");

            migrationBuilder.DropTable(
                name: "TicketTypes");

            migrationBuilder.DropTable(
                name: "TemplateWorkflowSteps");

            migrationBuilder.DropTable(
                name: "TemplateWorkflowStepActions");

            migrationBuilder.DropTable(
                name: "WorkflowSteps");

            migrationBuilder.DropTable(
                name: "WorkflowStepActions");

            migrationBuilder.DropTable(
                name: "WorkflowInstances");

            migrationBuilder.DropTable(
                name: "TemplateWorkflowTransitions");

            migrationBuilder.DropTable(
                name: "TemplateWorkflowVersions");
            migrationBuilder.Sql(@"DROP SEQUENCE ""RequestNumbers"";");
            migrationBuilder.Sql(@"DROP FUNCTION ""NoUpdate""();");
        }
    }
}
