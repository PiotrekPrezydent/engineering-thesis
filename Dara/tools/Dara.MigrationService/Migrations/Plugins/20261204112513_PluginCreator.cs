using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Plugins
{
    /// <inheritdoc />
    public partial class PluginCreator : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CreatorId",
                table: "Plugins",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // the plugins added before the column belong to the creator of their collection
            migrationBuilder.Sql("UPDATE p SET p.[CreatorId] = c.[CreatorId] FROM [Plugins] p JOIN [PluginCollections] c ON c.[Id] = p.[CollectionId]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatorId",
                table: "Plugins");
        }
    }
}
