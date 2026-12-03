using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Plugins
{
    /// <inheritdoc />
    public partial class StorageServers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ContainerPath",
                table: "PluginReleases",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "FileStorageServerId",
                table: "PluginReleases",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTime>(
                name: "LastValidatedAt",
                table: "PluginReleases",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RemoteFileName",
                table: "PluginReleases",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ContainerPath",
                table: "PluginCollections",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "FileStorageServerId",
                table: "PluginCollections",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "FileStorageServers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TypeName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Url = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AuthConfig = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileStorageServers", x => x.Id);
                });

            // TASK-ENG-064-D07: older rows point at the default server (the fixed id of DefaultFileStorageServer), the
            // folder of their collection and <plugin id>/<hash>.dll; no file is copied, so an older release without a
            // file on Dara.Storage.Api answers 404 until it is uploaded again or the databases are reset. The address
            // and the key of the server come from Dara.MigrationService right after the migrations.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [PluginCollections])
                    INSERT INTO [FileStorageServers] ([Id], [Name], [TypeName], [Url], [AuthConfig], [IsDefault])
                    VALUES ('5d0a4c3e-6b1f-4e64-9a1d-0064f11e5e01', N'Dara storage', N'dara-storage', N'http://localhost:5290/dara-plugins', N'{}', 1);

                UPDATE [PluginCollections]
                SET [FileStorageServerId] = '5d0a4c3e-6b1f-4e64-9a1d-0064f11e5e01',
                    [ContainerPath] = CASE WHEN [IsDefault] = 1
                        THEN N'server/' + LOWER(CONVERT(nvarchar(36), [Id]))
                        ELSE N'users/' + LOWER(CONVERT(nvarchar(36), [CreatorId])) + N'/' + LOWER(CONVERT(nvarchar(36), [Id])) END;

                UPDATE [r]
                SET [FileStorageServerId] = [c].[FileStorageServerId],
                    [ContainerPath] = [c].[ContainerPath],
                    [RemoteFileName] = LOWER(CONVERT(nvarchar(36), [p].[Id])) + N'/' + LOWER([r].[Hash]) + N'.dll'
                FROM [PluginReleases] AS [r]
                JOIN [Plugins] AS [p] ON [p].[Id] = [r].[PluginId]
                JOIN [PluginCollections] AS [c] ON [c].[Id] = [p].[CollectionId];
                """);

            migrationBuilder.CreateIndex(
                name: "IX_PluginReleases_FileStorageServerId",
                table: "PluginReleases",
                column: "FileStorageServerId");

            migrationBuilder.CreateIndex(
                name: "IX_PluginCollections_FileStorageServerId",
                table: "PluginCollections",
                column: "FileStorageServerId");

            migrationBuilder.CreateIndex(
                name: "IX_FileStorageServers_IsDefault",
                table: "FileStorageServers",
                column: "IsDefault",
                unique: true,
                filter: "[IsDefault] = 1");

            migrationBuilder.AddForeignKey(
                name: "FK_PluginCollections_FileStorageServers_FileStorageServerId",
                table: "PluginCollections",
                column: "FileStorageServerId",
                principalTable: "FileStorageServers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PluginReleases_FileStorageServers_FileStorageServerId",
                table: "PluginReleases",
                column: "FileStorageServerId",
                principalTable: "FileStorageServers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PluginCollections_FileStorageServers_FileStorageServerId",
                table: "PluginCollections");

            migrationBuilder.DropForeignKey(
                name: "FK_PluginReleases_FileStorageServers_FileStorageServerId",
                table: "PluginReleases");

            migrationBuilder.DropTable(
                name: "FileStorageServers");

            migrationBuilder.DropIndex(
                name: "IX_PluginReleases_FileStorageServerId",
                table: "PluginReleases");

            migrationBuilder.DropIndex(
                name: "IX_PluginCollections_FileStorageServerId",
                table: "PluginCollections");

            migrationBuilder.DropColumn(
                name: "ContainerPath",
                table: "PluginReleases");

            migrationBuilder.DropColumn(
                name: "FileStorageServerId",
                table: "PluginReleases");

            migrationBuilder.DropColumn(
                name: "LastValidatedAt",
                table: "PluginReleases");

            migrationBuilder.DropColumn(
                name: "RemoteFileName",
                table: "PluginReleases");

            migrationBuilder.DropColumn(
                name: "ContainerPath",
                table: "PluginCollections");

            migrationBuilder.DropColumn(
                name: "FileStorageServerId",
                table: "PluginCollections");
        }
    }
}
