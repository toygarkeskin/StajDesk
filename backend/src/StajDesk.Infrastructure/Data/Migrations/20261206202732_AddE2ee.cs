using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace StajDesk.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddE2ee : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "e2ee_devices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    IdentityKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SigningKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_e2ee_devices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_e2ee_devices_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "e2ee_messages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    SenderDeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_e2ee_messages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_e2ee_messages_users_RecipientId",
                        column: x => x.RecipientId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_e2ee_messages_users_SenderId",
                        column: x => x.SenderId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "e2ee_one_time_keys",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    KeyId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PublicKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ClaimedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_e2ee_one_time_keys", x => x.Id);
                    table.ForeignKey(
                        name: "FK_e2ee_one_time_keys_e2ee_devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "e2ee_devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "e2ee_envelopes",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    TargetDeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_e2ee_envelopes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_e2ee_envelopes_e2ee_messages_MessageId",
                        column: x => x.MessageId,
                        principalTable: "e2ee_messages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_e2ee_devices_IdentityKey",
                table: "e2ee_devices",
                column: "IdentityKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_e2ee_devices_UserId",
                table: "e2ee_devices",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_e2ee_envelopes_MessageId_TargetDeviceId",
                table: "e2ee_envelopes",
                columns: new[] { "MessageId", "TargetDeviceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_e2ee_envelopes_TargetDeviceId",
                table: "e2ee_envelopes",
                column: "TargetDeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_e2ee_messages_RecipientId_ReadAt",
                table: "e2ee_messages",
                columns: new[] { "RecipientId", "ReadAt" });

            migrationBuilder.CreateIndex(
                name: "IX_e2ee_messages_SenderId_RecipientId_CreatedAt",
                table: "e2ee_messages",
                columns: new[] { "SenderId", "RecipientId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_e2ee_one_time_keys_DeviceId_KeyId",
                table: "e2ee_one_time_keys",
                columns: new[] { "DeviceId", "KeyId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "e2ee_envelopes");

            migrationBuilder.DropTable(
                name: "e2ee_one_time_keys");

            migrationBuilder.DropTable(
                name: "e2ee_messages");

            migrationBuilder.DropTable(
                name: "e2ee_devices");
        }
    }
}
