using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Plugins
{
    /// <inheritdoc />
    public partial class PinInstallationDocumentation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "InstalledDocumentationId",
                table: "PluginInstallations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TargetDocumentationId",
                table: "PluginInstallations",
                type: "uniqueidentifier",
                nullable: true);

            // until now an installation used the newest documentation of its releases, so that one counts as accepted
            migrationBuilder.Sql("""
                UPDATE installation
                SET TargetDocumentationId = (
                        SELECT TOP 1 documentation.Id
                        FROM PluginDocumentations AS documentation
                        WHERE documentation.ReleaseId = installation.TargetReleaseId
                        ORDER BY documentation.CreatedAt DESC),
                    InstalledDocumentationId = (
                        SELECT TOP 1 documentation.Id
                        FROM PluginDocumentations AS documentation
                        WHERE documentation.ReleaseId = installation.InstalledReleaseId
                        ORDER BY documentation.CreatedAt DESC)
                FROM PluginInstallations AS installation;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "TargetDocumentationId",
                table: "PluginInstallations",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InstalledDocumentationId",
                table: "PluginInstallations");

            migrationBuilder.DropColumn(
                name: "TargetDocumentationId",
                table: "PluginInstallations");
        }
    }
}
