using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Identity
{
    /// <inheritdoc />
    public partial class AddRefreshTokenGrace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "GraceEndsAt",
                table: "UserSessionRefreshTokens",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GraceEndsAt",
                table: "UserSessionRefreshTokens");
        }
    }
}
