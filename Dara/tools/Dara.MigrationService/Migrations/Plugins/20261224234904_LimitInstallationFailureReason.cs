using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Plugins
{
    /// <inheritdoc />
    public partial class LimitInstallationFailureReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // a longer text would stop the change of the column
            migrationBuilder.Sql("""
                UPDATE PluginInstallations
                SET FailureReason = LEFT(FailureReason, 500)
                WHERE LEN(FailureReason) > 500;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "FailureReason",
                table: "PluginInstallations",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "FailureReason",
                table: "PluginInstallations",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldNullable: true);
        }
    }
}
