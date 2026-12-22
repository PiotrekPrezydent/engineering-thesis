using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Plugins
{
    /// <inheritdoc />
    public partial class AddUniquePluginNamesAndLastPluginAddedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Plugins",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<DateTime>(
                name: "LastPluginAddedAt",
                table: "FileStorageServers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Plugins_ServerId_OwnerId_Name",
                table: "Plugins",
                columns: new[] { "ServerId", "OwnerId", "Name" },
                unique: true,
                filter: "[IsRemoved] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Plugins_ServerId_OwnerId_Name",
                table: "Plugins");

            migrationBuilder.DropColumn(
                name: "LastPluginAddedAt",
                table: "FileStorageServers");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Plugins",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);
        }
    }
}
