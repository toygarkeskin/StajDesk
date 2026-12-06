using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StajDesk.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class EncryptPersonalData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Phone",
                table: "users",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true);

            // Mevcut tarihler ISO düz metne çevrilir (yyyy-MM-dd); uygulama açılışta bunları şifreler. Veri kaybı yok.
            migrationBuilder.Sql("""ALTER TABLE users ALTER COLUMN "BirthDate" TYPE text USING to_char("BirthDate", 'YYYY-MM-DD');""");

            migrationBuilder.AlterColumn<string>(
                name: "Bio",
                table: "users",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Geri alma güvenliği: şifreli değer varken sütun türünü değiştirmek veriyi bozardı; önce düz metne çevrilmelidir.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                  IF EXISTS (SELECT 1 FROM users WHERE "Phone" LIKE 'enc:%' OR "Bio" LIKE 'enc:%' OR "BirthDate" LIKE 'enc:%') THEN
                    RAISE EXCEPTION 'Şifreli kişisel veri var; geri almadan önce docs/guides/encryption.md içindeki çözme adımını uygulayın.';
                  END IF;
                END $$;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Phone",
                table: "users",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.Sql("""ALTER TABLE users ALTER COLUMN "BirthDate" TYPE date USING "BirthDate"::date;""");

            migrationBuilder.AlterColumn<string>(
                name: "Bio",
                table: "users",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);
        }
    }
}
