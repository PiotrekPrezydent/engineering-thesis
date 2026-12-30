using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Identity
{
    /// <inheritdoc />
    public partial class SeparatePanelSignIns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PanelSignIns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MainClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastUsedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PanelSignIns", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PanelSignIns_UserId",
                table: "PanelSignIns",
                column: "UserId");

            // the browsers stay signed in; the session of the main client held nothing else
            migrationBuilder.Sql("""
                INSERT PanelSignIns (Id, UserId, MainClientId, CreatedAt, LastUsedAt, EndedAt)
                SELECT signIn.Id, session.UserId, session.ClientId, signIn.CreatedAt, signIn.LastUsedAt, signIn.EndedAt
                FROM UserSessionPanelSignIns AS signIn
                JOIN UserSessions AS session ON session.Id = signIn.SessionId;
                """);

            migrationBuilder.DropTable(
                name: "UserSessionPanelSignIns");

            migrationBuilder.Sql("DELETE UserSessions WHERE Mode = 'Panel';");

            migrationBuilder.DropColumn(
                name: "Mode",
                table: "UserSessions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PanelSignIns");

            migrationBuilder.AddColumn<string>(
                name: "Mode",
                table: "UserSessions",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "UserSessionPanelSignIns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastUsedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSessionPanelSignIns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserSessionPanelSignIns_UserSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "UserSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserSessionPanelSignIns_SessionId",
                table: "UserSessionPanelSignIns",
                column: "SessionId");
        }
    }
}
