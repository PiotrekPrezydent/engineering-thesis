using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Identity
{
    // a read does not wait for a write and cannot end in a deadlock with it; the model does not change. ALTER DATABASE
    // cannot run in a transaction and needs no other connection to the database (the migration service runs before the api)
    /// <inheritdoc />
    public partial class ReadCommittedSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER DATABASE CURRENT SET READ_COMMITTED_SNAPSHOT ON;", suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER DATABASE CURRENT SET READ_COMMITTED_SNAPSHOT OFF;", suppressTransaction: true);
        }
    }
}
