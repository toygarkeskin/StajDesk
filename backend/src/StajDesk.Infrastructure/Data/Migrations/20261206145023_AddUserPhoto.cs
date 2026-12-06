using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StajDesk.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUserPhoto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PhotoFileId",
                table: "users",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_users_PhotoFileId",
                table: "users",
                column: "PhotoFileId");

            migrationBuilder.AddForeignKey(
                name: "FK_users_files_PhotoFileId",
                table: "users",
                column: "PhotoFileId",
                principalTable: "files",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_users_files_PhotoFileId",
                table: "users");

            migrationBuilder.DropIndex(
                name: "IX_users_PhotoFileId",
                table: "users");

            migrationBuilder.DropColumn(
                name: "PhotoFileId",
                table: "users");
        }
    }
}
