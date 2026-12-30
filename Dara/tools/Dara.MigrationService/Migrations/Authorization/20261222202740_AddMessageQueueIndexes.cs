using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Authorization
{
    /// <inheritdoc />
    public partial class AddMessageQueueIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_InternalCommands_ProcessedDate_EnqueuedAt",
                table: "InternalCommands");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_ParkedAt_NextAttemptAt",
                table: "OutboxMessages",
                columns: new[] { "ParkedAt", "NextAttemptAt" },
                filter: "[ProcessedDate] IS NULL")
                .Annotation("SqlServer:Include", new[] { "ProcessedDate", "OccurredOn", "Sequence", "Attempts" });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_ProcessedDate",
                table: "OutboxMessages",
                column: "ProcessedDate",
                filter: "[ProcessedDate] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InternalCommands_ParkedAt_EnqueuedAt",
                table: "InternalCommands",
                columns: new[] { "ParkedAt", "EnqueuedAt" },
                filter: "[ProcessedDate] IS NULL")
                .Annotation("SqlServer:Include", new[] { "ProcessedDate", "NextAttemptAt", "Attempts" });

            migrationBuilder.CreateIndex(
                name: "IX_InternalCommands_ProcessedDate",
                table: "InternalCommands",
                column: "ProcessedDate",
                filter: "[ProcessedDate] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InboxMessages_ParkedAt_NextAttemptAt",
                table: "InboxMessages",
                columns: new[] { "ParkedAt", "NextAttemptAt" },
                filter: "[ProcessedDate] IS NULL")
                .Annotation("SqlServer:Include", new[] { "ProcessedDate", "OccurredOn", "Attempts" });

            migrationBuilder.CreateIndex(
                name: "IX_InboxMessages_ProcessedDate",
                table: "InboxMessages",
                column: "ProcessedDate",
                filter: "[ProcessedDate] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_ParkedAt_NextAttemptAt",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_ProcessedDate",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_InternalCommands_ParkedAt_EnqueuedAt",
                table: "InternalCommands");

            migrationBuilder.DropIndex(
                name: "IX_InternalCommands_ProcessedDate",
                table: "InternalCommands");

            migrationBuilder.DropIndex(
                name: "IX_InboxMessages_ParkedAt_NextAttemptAt",
                table: "InboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_InboxMessages_ProcessedDate",
                table: "InboxMessages");

            migrationBuilder.CreateIndex(
                name: "IX_InternalCommands_ProcessedDate_EnqueuedAt",
                table: "InternalCommands",
                columns: new[] { "ProcessedDate", "EnqueuedAt" });
        }
    }
}
