using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StajDesk.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class DemoOturumu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsDemo",
                table: "refresh_tokens",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsDemo",
                table: "refresh_tokens");
        }
    }
}
