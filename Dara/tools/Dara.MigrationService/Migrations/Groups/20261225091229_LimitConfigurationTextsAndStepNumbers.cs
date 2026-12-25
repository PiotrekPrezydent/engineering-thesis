using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Groups
{
    /// <inheritdoc />
    public partial class LimitConfigurationTextsAndStepNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PlanSteps_ExecutionPlanId",
                table: "PlanSteps");

            Shorten(migrationBuilder, "Groups", "Name", 100);
            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Groups",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            Shorten(migrationBuilder, "AgentConfigurations", "ProviderName", 50);
            migrationBuilder.AlterColumn<string>(
                name: "ProviderName",
                table: "AgentConfigurations",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            Shorten(migrationBuilder, "AgentConfigurations", "Name", 100);
            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "AgentConfigurations",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            Shorten(migrationBuilder, "AgentConfigurations", "ModelName", 200);
            migrationBuilder.AlterColumn<string>(
                name: "ModelName",
                table: "AgentConfigurations",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            Shorten(migrationBuilder, "AgentApiKeys", "ProviderName", 50);
            migrationBuilder.AlterColumn<string>(
                name: "ProviderName",
                table: "AgentApiKeys",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            Shorten(migrationBuilder, "AgentApiKeys", "Name", 100);
            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "AgentApiKeys",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_PlanSteps_ExecutionPlanId_Number",
                table: "PlanSteps",
                columns: new[] { "ExecutionPlanId", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PlanSteps_ExecutionPlanId_Number",
                table: "PlanSteps");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Groups",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "ProviderName",
                table: "AgentConfigurations",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "AgentConfigurations",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "ModelName",
                table: "AgentConfigurations",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "ProviderName",
                table: "AgentApiKeys",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "AgentApiKeys",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.CreateIndex(
                name: "IX_PlanSteps_ExecutionPlanId",
                table: "PlanSteps",
                column: "ExecutionPlanId");
        }

        // a longer value would stop the change of the column; names are only labels, and no provider or model has a name this long
        private static void Shorten(MigrationBuilder migrationBuilder, string table, string column, int length)
        {
            migrationBuilder.Sql(
                $"UPDATE [{table}] SET [{column}] = LEFT([{column}], {length}) WHERE DATALENGTH([{column}]) > {2 * length};");
        }
    }
}
