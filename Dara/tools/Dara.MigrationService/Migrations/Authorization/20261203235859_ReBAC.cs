using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Authorization
{
    /// <inheritdoc />
    public partial class ReBAC : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ADR-0035: access comes from the relations the modules publish from now on, so the assignments of the old
            // roles (ADR-0025) go; only the administrators of the server stay, as additional roles on every server.
            // Accounts of an existing database get no relations here (they live in other databases): run the
            // migration service with --reset to start from the seed
            migrationBuilder.Sql("DELETE FROM [RoleAssignments] WHERE [RoleCode] <> 'Authorization.ServerAdmin'");

            migrationBuilder.DropTable(
                name: "Permissions");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropIndex(
                name: "IX_RoleAssignments_ScopeId",
                table: "RoleAssignments");

            migrationBuilder.DropIndex(
                name: "IX_RoleAssignments_SubjectId_RoleCode_ScopeId",
                table: "RoleAssignments");

            migrationBuilder.DropColumn(
                name: "ScopeCode",
                table: "RoleAssignments");

            migrationBuilder.DropColumn(
                name: "ScopeId",
                table: "RoleAssignments");

            migrationBuilder.AlterColumn<string>(
                name: "SubjectId",
                table: "RoleAssignments",
                type: "varchar(64)",
                unicode: false,
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<string>(
                name: "RoleCode",
                table: "RoleAssignments",
                type: "varchar(128)",
                unicode: false,
                maxLength: 128,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AddColumn<string>(
                name: "ObjectId",
                table: "RoleAssignments",
                type: "varchar(64)",
                unicode: false,
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ObjectType",
                table: "RoleAssignments",
                type: "varchar(128)",
                unicode: false,
                maxLength: 128,
                nullable: false,
                defaultValue: "");

            // the ids are text in the form of EntityIds.Of (a lower case guid "D")
            migrationBuilder.Sql("UPDATE [RoleAssignments] SET [SubjectId] = LOWER([SubjectId]), [ObjectType] = 'Authorization.Server', [ObjectId] = '*'");

            migrationBuilder.CreateTable(
                name: "AuthorizationSchema",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    FormatVersion = table.Column<int>(type: "int", nullable: false),
                    Hash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthorizationSchema", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RelationTuples",
                columns: table => new
                {
                    ObjectType = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                    ObjectId = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    Relation = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    SubjectType = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                    SubjectId = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RelationTuples", x => new { x.ObjectType, x.ObjectId, x.Relation, x.SubjectType, x.SubjectId });
                });

            migrationBuilder.CreateTable(
                name: "SchemaPaths",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleCode = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                    EntityType = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Steps = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SchemaId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SchemaPaths", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SchemaPaths_AuthorizationSchema_SchemaId",
                        column: x => x.SchemaId,
                        principalTable: "AuthorizationSchema",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RoleAssignments_ObjectType_ObjectId",
                table: "RoleAssignments",
                columns: new[] { "ObjectType", "ObjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_RoleAssignments_SubjectId_RoleCode_ObjectId",
                table: "RoleAssignments",
                columns: new[] { "SubjectId", "RoleCode", "ObjectId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RelationTuples_SubjectType_SubjectId_Relation_ObjectType",
                table: "RelationTuples",
                columns: new[] { "SubjectType", "SubjectId", "Relation", "ObjectType" });

            migrationBuilder.CreateIndex(
                name: "IX_SchemaPaths_RoleCode_Number",
                table: "SchemaPaths",
                columns: new[] { "RoleCode", "Number" });

            migrationBuilder.CreateIndex(
                name: "IX_SchemaPaths_SchemaId",
                table: "SchemaPaths",
                column: "SchemaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RelationTuples");

            migrationBuilder.DropTable(
                name: "SchemaPaths");

            migrationBuilder.DropTable(
                name: "AuthorizationSchema");

            migrationBuilder.DropIndex(
                name: "IX_RoleAssignments_ObjectType_ObjectId",
                table: "RoleAssignments");

            migrationBuilder.DropIndex(
                name: "IX_RoleAssignments_SubjectId_RoleCode_ObjectId",
                table: "RoleAssignments");

            migrationBuilder.DropColumn(
                name: "ObjectId",
                table: "RoleAssignments");

            migrationBuilder.DropColumn(
                name: "ObjectType",
                table: "RoleAssignments");

            migrationBuilder.AlterColumn<Guid>(
                name: "SubjectId",
                table: "RoleAssignments",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(64)",
                oldUnicode: false,
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "RoleCode",
                table: "RoleAssignments",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(128)",
                oldUnicode: false,
                oldMaxLength: 128);

            migrationBuilder.AddColumn<string>(
                name: "ScopeCode",
                table: "RoleAssignments",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "ScopeId",
                table: "RoleAssignments",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "Permissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Module = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ScopeCode = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permissions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    CompanionRoleCodes = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ManageableRoleCodes = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Module = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PermissionCodes = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ScopeCode = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RoleAssignments_ScopeId",
                table: "RoleAssignments",
                column: "ScopeId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleAssignments_SubjectId_RoleCode_ScopeId",
                table: "RoleAssignments",
                columns: new[] { "SubjectId", "RoleCode", "ScopeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_Code",
                table: "Permissions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Roles_Code",
                table: "Roles",
                column: "Code",
                unique: true);
        }
    }
}
