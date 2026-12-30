using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Plugins
{
    /// <inheritdoc />
    public partial class EncryptStorageServerAuthConfig : Migration
    {
        // sql does not know the key: the plain values only move here, SecretUpdate encrypts them right after the migrations. The api
        // never sends a value that is still plain
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "AuthConfig",
                table: "FileStorageServers",
                newName: "EncryptedAuthConfig");

            migrationBuilder.AlterColumn<string>(
                name: "EncryptedAuthConfig",
                table: "FileStorageServers",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            // a server without credentials
            migrationBuilder.Sql("""
                UPDATE FileStorageServers
                SET EncryptedAuthConfig = NULL
                WHERE EncryptedAuthConfig = N'{}';
                """);
        }

        // encrypted credentials cannot be opened here and the earlier version cannot read them, so they must be entered again
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE FileStorageServers
                SET EncryptedAuthConfig = N'{}'
                WHERE EncryptedAuthConfig IS NULL OR EncryptedAuthConfig NOT LIKE N'{%';
                """);

            migrationBuilder.AlterColumn<string>(
                name: "EncryptedAuthConfig",
                table: "FileStorageServers",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.RenameColumn(
                name: "EncryptedAuthConfig",
                table: "FileStorageServers",
                newName: "AuthConfig");
        }
    }
}
