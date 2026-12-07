using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pufzi.Data.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddMessagingModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Conversations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    CustomerUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastMessageSequence = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    LastMessageAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Conversations", x => x.Id);
                    table.CheckConstraint("CK_Conversations_Customer", "(\"Type\" = 1 AND \"CustomerUserId\" IS NOT NULL)\r\nOR\r\n(\"Type\" = 2 AND \"CustomerUserId\" IS NULL)");
                    table.CheckConstraint("CK_Conversations_Dates", "\"UpdatedAt\" >= \"CreatedAt\"\r\nAND\r\n(\"LastMessageAt\" IS NULL OR \"LastMessageAt\" >= \"CreatedAt\")");
                    table.CheckConstraint("CK_Conversations_LastMessage", "(\"LastMessageSequence\" = 0 AND \"LastMessageAt\" IS NULL)\r\nOR\r\n(\"LastMessageSequence\" > 0 AND \"LastMessageAt\" IS NOT NULL)");
                    table.CheckConstraint("CK_Conversations_LastMessageSequence", "\"LastMessageSequence\" >= 0");
                    table.CheckConstraint("CK_Conversations_Type", "\"Type\" IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_Conversations_Businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Conversations_Users_CustomerUserId",
                        column: x => x.CustomerUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WebPushSubscriptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Endpoint = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: false),
                    EndpointHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    P256dh = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Auth = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, defaultValue: "ro"),
                    UserAgent = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    RegistrationVersion = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastSuccessfulPushAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeactivatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WebPushSubscriptions", x => x.Id);
                    table.CheckConstraint("CK_WebPushSubscriptions_ActiveState", "(\"IsActive\" = TRUE AND \"DeactivatedAt\" IS NULL)\r\nOR\r\n(\"IsActive\" = FALSE AND \"DeactivatedAt\" IS NOT NULL)");
                    table.CheckConstraint("CK_WebPushSubscriptions_Auth", "char_length(btrim(\"Auth\")) > 0");
                    table.CheckConstraint("CK_WebPushSubscriptions_Dates", "\"UpdatedAt\" >= \"CreatedAt\"\r\nAND\r\n(\"LastSeenAt\" IS NULL OR \"LastSeenAt\" >= \"CreatedAt\")\r\nAND\r\n(\r\n    \"LastSuccessfulPushAt\" IS NULL\r\n    OR \"LastSuccessfulPushAt\" >= \"CreatedAt\"\r\n)\r\nAND\r\n(\r\n    \"DeactivatedAt\" IS NULL\r\n    OR \"DeactivatedAt\" >= \"CreatedAt\"\r\n)");
                    table.CheckConstraint("CK_WebPushSubscriptions_Endpoint", "\"Endpoint\" LIKE 'https://%'");
                    table.CheckConstraint("CK_WebPushSubscriptions_EndpointHash", "\"EndpointHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_WebPushSubscriptions_Language", "\"Language\" IN ('ro', 'en', 'hu')");
                    table.CheckConstraint("CK_WebPushSubscriptions_P256dh", "char_length(btrim(\"P256dh\")) > 0");
                    table.CheckConstraint("CK_WebPushSubscriptions_RegistrationVersion", "\"RegistrationVersion\" >= 0");
                    table.CheckConstraint("CK_WebPushSubscriptions_SessionId", "\"SessionId\" <>\r\n'00000000-0000-0000-0000-000000000000'::uuid");
                    table.ForeignKey(
                        name: "FK_WebPushSubscriptions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ChatMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientMessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false),
                    SenderUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SenderType = table.Column<int>(type: "integer", nullable: false),
                    SenderBusinessMembershipId = table.Column<Guid>(type: "uuid", nullable: true),
                    Content = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: true),
                    ReplyToMessageId = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EditedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatMessages", x => x.Id);
                    table.UniqueConstraint("AK_ChatMessages_ConversationId_Id", x => new { x.ConversationId, x.Id });
                    table.CheckConstraint("CK_ChatMessages_ClientMessageId", "\"ClientMessageId\" <>\r\n'00000000-0000-0000-0000-000000000000'::uuid");
                    table.CheckConstraint("CK_ChatMessages_Content", "\"Content\" IS NULL\r\nOR\r\nchar_length(btrim(\"Content\")) > 0");
                    table.CheckConstraint("CK_ChatMessages_Dates", "(\"EditedAt\" IS NULL OR \"EditedAt\" >= \"CreatedAt\")\r\nAND\r\n(\"DeletedAt\" IS NULL OR \"DeletedAt\" >= \"CreatedAt\")\r\nAND\r\n(\r\n    \"DeletedAt\" IS NULL\r\n    OR \"EditedAt\" IS NULL\r\n    OR \"DeletedAt\" >= \"EditedAt\"\r\n)");
                    table.CheckConstraint("CK_ChatMessages_DeletedContent", "\"DeletedAt\" IS NULL OR \"Content\" IS NULL");
                    table.CheckConstraint("CK_ChatMessages_ReplyToSelf", "\"ReplyToMessageId\" IS NULL\r\nOR\r\n\"ReplyToMessageId\" <> \"Id\"");
                    table.CheckConstraint("CK_ChatMessages_SenderMembership", "(\"SenderType\" = 1 AND \"SenderBusinessMembershipId\" IS NULL)\r\nOR\r\n(\"SenderType\" = 2 AND \"SenderBusinessMembershipId\" IS NOT NULL)");
                    table.CheckConstraint("CK_ChatMessages_SenderType", "\"SenderType\" IN (1, 2)");
                    table.CheckConstraint("CK_ChatMessages_Sequence", "\"Sequence\" > 0");
                    table.CheckConstraint("CK_ChatMessages_Version", "\"Version\" >= 1");
                    table.ForeignKey(
                        name: "FK_ChatMessages_BusinessMemberships_SenderBusinessMembershipId",
                        column: x => x.SenderBusinessMembershipId,
                        principalTable: "BusinessMemberships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatMessages_ChatMessages_ConversationId_ReplyToMessageId",
                        columns: x => new { x.ConversationId, x.ReplyToMessageId },
                        principalTable: "ChatMessages",
                        principalColumns: new[] { "ConversationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatMessages_Conversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "Conversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ChatMessages_Users_SenderUserId",
                        column: x => x.SenderUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConversationParticipants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    BusinessMembershipId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    IsMuted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    IsArchived = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    VisibleFromSequence = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    LastReadSequence = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    LastReadAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    JoinedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LeftAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConversationParticipants", x => x.Id);
                    table.CheckConstraint("CK_ConversationParticipants_ActiveState", "(\"IsActive\" = TRUE AND \"LeftAt\" IS NULL)\r\nOR\r\n(\"IsActive\" = FALSE AND \"LeftAt\" IS NOT NULL)");
                    table.CheckConstraint("CK_ConversationParticipants_Dates", "\"UpdatedAt\" >= \"JoinedAt\"\r\nAND\r\n(\"LeftAt\" IS NULL OR \"LeftAt\" >= \"JoinedAt\")\r\nAND\r\n(\"LastReadAt\" IS NULL OR \"LastReadAt\" >= \"JoinedAt\")");
                    table.CheckConstraint("CK_ConversationParticipants_LastReadSequence", "\"LastReadSequence\" >= 0\r\nAND\r\n\"LastReadSequence\" >= \"VisibleFromSequence\" - 1");
                    table.CheckConstraint("CK_ConversationParticipants_Membership", "(\"Type\" = 1 AND \"BusinessMembershipId\" IS NULL)\r\nOR\r\n(\"Type\" = 2 AND \"BusinessMembershipId\" IS NOT NULL)");
                    table.CheckConstraint("CK_ConversationParticipants_Type", "\"Type\" IN (1, 2)");
                    table.CheckConstraint("CK_ConversationParticipants_VisibleFromSequence", "\"VisibleFromSequence\" >= 1");
                    table.ForeignKey(
                        name: "FK_ConversationParticipants_BusinessMemberships_BusinessMember~",
                        column: x => x.BusinessMembershipId,
                        principalTable: "BusinessMemberships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConversationParticipants_Conversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "Conversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConversationParticipants_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChatMessageAttachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChatMessageId = table.Column<Guid>(type: "uuid", nullable: true),
                    UploadedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    UploadedByType = table.Column<int>(type: "integer", nullable: false),
                    UploadedByBusinessMembershipId = table.Column<Guid>(type: "uuid", nullable: true),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    OriginalFileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    BlobName = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    RejectionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ValidatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    BlobDeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatMessageAttachments", x => x.Id);
                    table.CheckConstraint("CK_ChatMessageAttachments_BlobDeletedState", "\"BlobDeletedAt\" IS NULL\r\nOR\r\n(\r\n    \"Status\" = 5\r\n    AND \"DeletedAt\" IS NOT NULL\r\n    AND \"BlobDeletedAt\" >= \"DeletedAt\"\r\n)");
                    table.CheckConstraint("CK_ChatMessageAttachments_BlobName", "char_length(btrim(\"BlobName\")) > 0");
                    table.CheckConstraint("CK_ChatMessageAttachments_Dates", "\"UpdatedAt\" >= \"CreatedAt\"\r\nAND\r\n(\"UploadedAt\" IS NULL OR \"UploadedAt\" >= \"CreatedAt\")\r\nAND\r\n(\r\n    \"ValidatedAt\" IS NULL\r\n    OR\r\n    (\r\n        \"UploadedAt\" IS NOT NULL\r\n        AND \"ValidatedAt\" >= \"UploadedAt\"\r\n    )\r\n)\r\nAND\r\n(\"DeletedAt\" IS NULL OR \"DeletedAt\" >= \"CreatedAt\")\r\nAND\r\n(\"ExpiresAt\" IS NULL OR \"ExpiresAt\" >= \"CreatedAt\")");
                    table.CheckConstraint("CK_ChatMessageAttachments_DeletedState", "(\"Status\" = 5 AND \"DeletedAt\" IS NOT NULL)\r\nOR\r\n(\"Status\" <> 5 AND \"DeletedAt\" IS NULL)");
                    table.CheckConstraint("CK_ChatMessageAttachments_Expiration", "(\r\n    \"ChatMessageId\" IS NOT NULL\r\n    AND \"ExpiresAt\" IS NULL\r\n)\r\nOR\r\n(\r\n    \"ChatMessageId\" IS NULL\r\n    AND\r\n    (\"ExpiresAt\" IS NOT NULL OR \"Status\" = 5)\r\n)");
                    table.CheckConstraint("CK_ChatMessageAttachments_Membership", "(\"UploadedByType\" = 1 AND \"UploadedByBusinessMembershipId\" IS NULL)\r\nOR\r\n(\"UploadedByType\" = 2 AND \"UploadedByBusinessMembershipId\" IS NOT NULL)");
                    table.CheckConstraint("CK_ChatMessageAttachments_MessageState", "\"ChatMessageId\" IS NULL\r\nOR\r\n\"Status\" IN (3, 5)");
                    table.CheckConstraint("CK_ChatMessageAttachments_OriginalFileName", "char_length(btrim(\"OriginalFileName\")) > 0");
                    table.CheckConstraint("CK_ChatMessageAttachments_ReadyState", "\"Status\" <> 3\r\nOR\r\n(\r\n    \"UploadedAt\" IS NOT NULL\r\n    AND \"ValidatedAt\" IS NOT NULL\r\n    AND \"Sha256Hash\" IS NOT NULL\r\n)");
                    table.CheckConstraint("CK_ChatMessageAttachments_Sha256Hash", "\"Sha256Hash\" IS NULL\r\nOR\r\n\"Sha256Hash\" ~ '^[0-9a-fA-F]{64}$'");
                    table.CheckConstraint("CK_ChatMessageAttachments_SizeBytes", "\"SizeBytes\" > 0");
                    table.CheckConstraint("CK_ChatMessageAttachments_Status", "\"Status\" IN (1, 2, 3, 4, 5)");
                    table.CheckConstraint("CK_ChatMessageAttachments_Type", "\"Type\" IN (1, 2)");
                    table.CheckConstraint("CK_ChatMessageAttachments_UploadedByType", "\"UploadedByType\" IN (1, 2)");
                    table.CheckConstraint("CK_ChatMessageAttachments_UploadState", "\"Status\" NOT IN (2, 3)\r\nOR\r\n\"UploadedAt\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ChatMessageAttachments_BusinessMemberships_UploadedByBusine~",
                        column: x => x.UploadedByBusinessMembershipId,
                        principalTable: "BusinessMemberships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatMessageAttachments_ChatMessages_ConversationId_ChatMess~",
                        columns: x => new { x.ConversationId, x.ChatMessageId },
                        principalTable: "ChatMessages",
                        principalColumns: new[] { "ConversationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatMessageAttachments_Conversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "Conversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatMessageAttachments_Users_UploadedByUserId",
                        column: x => x.UploadedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChatMessageReactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ChatMessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParticipantType = table.Column<int>(type: "integer", nullable: false),
                    BusinessMembershipId = table.Column<Guid>(type: "uuid", nullable: true),
                    Emoji = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatMessageReactions", x => x.Id);
                    table.CheckConstraint("CK_ChatMessageReactions_Dates", "\"UpdatedAt\" >= \"CreatedAt\"");
                    table.CheckConstraint("CK_ChatMessageReactions_Emoji", "char_length(btrim(\"Emoji\")) > 0");
                    table.CheckConstraint("CK_ChatMessageReactions_Membership", "(\"ParticipantType\" = 1 AND \"BusinessMembershipId\" IS NULL)\r\nOR\r\n(\"ParticipantType\" = 2 AND \"BusinessMembershipId\" IS NOT NULL)");
                    table.CheckConstraint("CK_ChatMessageReactions_ParticipantType", "\"ParticipantType\" IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_ChatMessageReactions_BusinessMemberships_BusinessMembership~",
                        column: x => x.BusinessMembershipId,
                        principalTable: "BusinessMemberships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatMessageReactions_ChatMessages_ChatMessageId",
                        column: x => x.ChatMessageId,
                        principalTable: "ChatMessages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ChatMessageReactions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChatOutbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChatMessageId = table.Column<Guid>(type: "uuid", nullable: true),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    DataJson = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AvailableAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ProcessedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SignalRProcessedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NotificationsProcessedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    LockId = table.Column<Guid>(type: "uuid", nullable: true),
                    LockedUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatOutbox", x => x.Id);
                    table.CheckConstraint("CK_ChatOutbox_AttemptCount", "\"AttemptCount\" >= 0");
                    table.CheckConstraint("CK_ChatOutbox_DataJson", "jsonb_typeof(\"DataJson\") = 'object'");
                    table.CheckConstraint("CK_ChatOutbox_Dates", "\"AvailableAt\" >= \"CreatedAt\"\r\nAND\r\n(\"ProcessedAt\" IS NULL OR \"ProcessedAt\" >= \"CreatedAt\")\r\nAND\r\n(\"FailedAt\" IS NULL OR \"FailedAt\" >= \"CreatedAt\")\r\nAND\r\n(\"SignalRProcessedAt\" IS NULL OR \"SignalRProcessedAt\" >= \"CreatedAt\")\r\nAND\r\n(\"NotificationsProcessedAt\" IS NULL OR \"NotificationsProcessedAt\" >= \"CreatedAt\")\r\nAND\r\n(\r\n    \"ProcessedAt\" IS NULL\r\n    OR\r\n    (\r\n        \"ProcessedAt\" >= \"SignalRProcessedAt\"\r\n        AND \"ProcessedAt\" >= \"NotificationsProcessedAt\"\r\n    )\r\n)");
                    table.CheckConstraint("CK_ChatOutbox_LockPair", "(\"LockId\" IS NULL AND \"LockedUntil\" IS NULL)\r\nOR\r\n(\"LockId\" IS NOT NULL AND \"LockedUntil\" IS NOT NULL)");
                    table.CheckConstraint("CK_ChatOutbox_MessageRequired", "\"Type\" NOT IN (2, 3, 4, 6, 7)\r\nOR\r\n\"ChatMessageId\" IS NOT NULL");
                    table.CheckConstraint("CK_ChatOutbox_ProcessedState", "\"ProcessedAt\" IS NULL\r\nOR\r\n(\r\n    \"SignalRProcessedAt\" IS NOT NULL\r\n    AND \"NotificationsProcessedAt\" IS NOT NULL\r\n)");
                    table.CheckConstraint("CK_ChatOutbox_TerminalLock", "(\r\n    \"ProcessedAt\" IS NULL\r\n    AND \"FailedAt\" IS NULL\r\n)\r\nOR\r\n(\r\n    \"LockId\" IS NULL\r\n    AND \"LockedUntil\" IS NULL\r\n)");
                    table.CheckConstraint("CK_ChatOutbox_TerminalState", "\"ProcessedAt\" IS NULL\r\nOR\r\n\"FailedAt\" IS NULL");
                    table.CheckConstraint("CK_ChatOutbox_Type", "\"Type\" BETWEEN 1 AND 8");
                    table.ForeignKey(
                        name: "FK_ChatOutbox_ChatMessages_ConversationId_ChatMessageId",
                        columns: x => new { x.ConversationId, x.ChatMessageId },
                        principalTable: "ChatMessages",
                        principalColumns: new[] { "ConversationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatOutbox_Conversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "Conversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessageAttachments_BlobName",
                table: "ChatMessageAttachments",
                column: "BlobName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessageAttachments_ConversationId_ChatMessageId",
                table: "ChatMessageAttachments",
                columns: new[] { "ConversationId", "ChatMessageId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessageAttachments_PendingBlobDeletion",
                table: "ChatMessageAttachments",
                column: "DeletedAt",
                filter: "\"Status\" = 5\r\nAND \"BlobDeletedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessageAttachments_PendingExpiration",
                table: "ChatMessageAttachments",
                column: "ExpiresAt",
                filter: "\"ChatMessageId\" IS NULL\r\nAND \"Status\" <> 5\r\nAND \"ExpiresAt\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessageAttachments_UploadedByBusinessMembershipId",
                table: "ChatMessageAttachments",
                column: "UploadedByBusinessMembershipId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessageAttachments_UploadedByUserId_Status_CreatedAt",
                table: "ChatMessageAttachments",
                columns: new[] { "UploadedByUserId", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessageReactions_BusinessMembershipId",
                table: "ChatMessageReactions",
                column: "BusinessMembershipId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessageReactions_ChatMessageId_Emoji",
                table: "ChatMessageReactions",
                columns: new[] { "ChatMessageId", "Emoji" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessageReactions_UserId",
                table: "ChatMessageReactions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_ChatMessageReactions_BusinessMember",
                table: "ChatMessageReactions",
                columns: new[] { "ChatMessageId", "BusinessMembershipId" },
                unique: true,
                filter: "\"ParticipantType\" = 2");

            migrationBuilder.CreateIndex(
                name: "UX_ChatMessageReactions_Customer",
                table: "ChatMessageReactions",
                columns: new[] { "ChatMessageId", "UserId" },
                unique: true,
                filter: "\"ParticipantType\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_ConversationId_ReplyToMessageId",
                table: "ChatMessages",
                columns: new[] { "ConversationId", "ReplyToMessageId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_ConversationId_Sequence",
                table: "ChatMessages",
                columns: new[] { "ConversationId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_SenderBusinessMembershipId_CreatedAt",
                table: "ChatMessages",
                columns: new[] { "SenderBusinessMembershipId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_SenderUserId_CreatedAt",
                table: "ChatMessages",
                columns: new[] { "SenderUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "UX_ChatMessages_Customer_ClientMessageId",
                table: "ChatMessages",
                columns: new[] { "ConversationId", "SenderUserId", "ClientMessageId" },
                unique: true,
                filter: "\"SenderType\" = 1");

            migrationBuilder.CreateIndex(
                name: "UX_ChatMessages_Member_ClientMessageId",
                table: "ChatMessages",
                columns: new[] { "ConversationId", "SenderBusinessMembershipId", "ClientMessageId" },
                unique: true,
                filter: "\"SenderType\" = 2");

            migrationBuilder.CreateIndex(
                name: "IX_ChatOutbox_ConversationId_ChatMessageId",
                table: "ChatOutbox",
                columns: new[] { "ConversationId", "ChatMessageId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatOutbox_ConversationId_CreatedAt",
                table: "ChatOutbox",
                columns: new[] { "ConversationId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatOutbox_FailedAt",
                table: "ChatOutbox",
                column: "FailedAt",
                filter: "\"FailedAt\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ChatOutbox_Pending",
                table: "ChatOutbox",
                columns: new[] { "AvailableAt", "LockedUntil" },
                filter: "\"ProcessedAt\" IS NULL\r\nAND \"FailedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ChatOutbox_ProcessedAt",
                table: "ChatOutbox",
                column: "ProcessedAt",
                filter: "\"ProcessedAt\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ConversationParticipants_BusinessMembershipId_IsActive",
                table: "ConversationParticipants",
                columns: new[] { "BusinessMembershipId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ConversationParticipants_ConversationId_IsActive",
                table: "ConversationParticipants",
                columns: new[] { "ConversationId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ConversationParticipants_UserId_IsActive_IsArchived",
                table: "ConversationParticipants",
                columns: new[] { "UserId", "IsActive", "IsArchived" });

            migrationBuilder.CreateIndex(
                name: "UX_ConversationParticipants_BusinessMember",
                table: "ConversationParticipants",
                columns: new[] { "ConversationId", "BusinessMembershipId" },
                unique: true,
                filter: "\"Type\" = 2");

            migrationBuilder.CreateIndex(
                name: "UX_ConversationParticipants_Customer",
                table: "ConversationParticipants",
                columns: new[] { "ConversationId", "UserId" },
                unique: true,
                filter: "\"Type\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_BusinessId_CustomerUserId",
                table: "Conversations",
                columns: new[] { "BusinessId", "CustomerUserId" },
                unique: true,
                filter: "\"Type\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_BusinessId_LastMessageAt_Id",
                table: "Conversations",
                columns: new[] { "BusinessId", "LastMessageAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_CustomerUserId_LastMessageAt_Id",
                table: "Conversations",
                columns: new[] { "CustomerUserId", "LastMessageAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "UX_Conversations_BusinessTeam",
                table: "Conversations",
                column: "BusinessId",
                unique: true,
                filter: "\"Type\" = 2");

            migrationBuilder.CreateIndex(
                name: "IX_WebPushSubscriptions_DeactivatedAt",
                table: "WebPushSubscriptions",
                column: "DeactivatedAt",
                filter: "\"IsActive\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "IX_WebPushSubscriptions_EndpointHash",
                table: "WebPushSubscriptions",
                column: "EndpointHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebPushSubscriptions_ExpiresAt",
                table: "WebPushSubscriptions",
                column: "ExpiresAt",
                filter: "\"IsActive\" = TRUE\r\nAND \"ExpiresAt\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WebPushSubscriptions_UserId_IsActive",
                table: "WebPushSubscriptions",
                columns: new[] { "UserId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_WebPushSubscriptions_UserId_SessionId_IsActive",
                table: "WebPushSubscriptions",
                columns: new[] { "UserId", "SessionId", "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChatMessageAttachments");

            migrationBuilder.DropTable(
                name: "ChatMessageReactions");

            migrationBuilder.DropTable(
                name: "ChatOutbox");

            migrationBuilder.DropTable(
                name: "ConversationParticipants");

            migrationBuilder.DropTable(
                name: "WebPushSubscriptions");

            migrationBuilder.DropTable(
                name: "ChatMessages");

            migrationBuilder.DropTable(
                name: "Conversations");
        }
    }
}
