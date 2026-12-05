using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Authorization
{
    /// <inheritdoc />
    public partial class RelationsOnly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // the schema is built from the code of the modules at the start of the api, so its tables go; the
            // administrators of the server become relations of the server, the tuples of renamed relations get their new
            // names, the rungs granted through the api (admin, authorized) become editors and moderators, and tuples of
            // relations no module declares any more are removed
            migrationBuilder.Sql(@"
INSERT INTO [RelationTuples] ([ObjectType], [ObjectId], [Relation], [SubjectType], [SubjectId])
SELECT DISTINCT 'authorization.server', 'main', 'admin', 'identity.client', LOWER(a.[SubjectId])
FROM [RoleAssignments] a
WHERE a.[ObjectType] = 'authorization.server'
  AND NOT EXISTS (SELECT 1 FROM [RelationTuples] t WHERE t.[ObjectType] = 'authorization.server' AND t.[ObjectId] = 'main'
                  AND t.[Relation] = 'admin' AND t.[SubjectType] = 'identity.client' AND t.[SubjectId] = LOWER(a.[SubjectId]));

DECLARE @renames TABLE ([ObjectType] varchar(128), [Old] varchar(64), [New] varchar(64));
INSERT INTO @renames VALUES
    ('identity.client', 'owner', 'account'),
    ('plugins.plugin_installation', 'owner', 'client'),
    ('plugins.storage_server', 'admin', 'moderator'),
    ('plugins.storage_server', 'authorized', 'moderator'),
    ('plugins.plugin_collection', 'admin', 'editor'),
    ('plugins.plugin_collection', 'authorized', 'editor'),
    ('plugins.plugin', 'admin', 'editor'),
    ('plugins.plugin', 'authorized', 'editor'),
    ('orchestration.agent_run', 'creator', 'parent'),
    ('orchestration.execution_plan', 'creator', 'parent');

INSERT INTO [RelationTuples] ([ObjectType], [ObjectId], [Relation], [SubjectType], [SubjectId])
SELECT DISTINCT t.[ObjectType], t.[ObjectId], r.[New], t.[SubjectType], t.[SubjectId]
FROM [RelationTuples] t JOIN @renames r ON r.[ObjectType] = t.[ObjectType] AND r.[Old] = t.[Relation]
WHERE NOT EXISTS (SELECT 1 FROM [RelationTuples] n WHERE n.[ObjectType] = t.[ObjectType] AND n.[ObjectId] = t.[ObjectId]
                  AND n.[Relation] = r.[New] AND n.[SubjectType] = t.[SubjectType] AND n.[SubjectId] = t.[SubjectId]);

DELETE FROM [RelationTuples]
WHERE [ObjectType] + '#' + [Relation] NOT IN (
    'authorization.server#admin',
    'identity.user#main_panel', 'identity.user#authorized_client', 'identity.client#account',
    'groups.group#owner', 'groups.group#member',
    'plugins.storage_server#owner', 'plugins.storage_server#moderator',
    'plugins.plugin_collection#owner', 'plugins.plugin_collection#editor', 'plugins.plugin_collection#subscriber',
    'plugins.plugin_collection#parent',
    'plugins.plugin#owner', 'plugins.plugin#editor', 'plugins.plugin#subscriber', 'plugins.plugin#parent',
    'plugins.plugin_installation#client',
    'orchestration.agent_run#author', 'orchestration.agent_run#parent', 'orchestration.execution_plan#parent',
    'orchestration.function_call#parent', 'orchestration.function_call#tool',
    'orchestration.participant_tool#executor', 'orchestration.participant_tool#parent');
");

            migrationBuilder.DropTable(
                name: "RoleAssignments");

            migrationBuilder.DropTable(
                name: "SchemaPaths");

            migrationBuilder.DropTable(
                name: "AuthorizationSchema");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuthorizationSchema",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    FormatVersion = table.Column<int>(type: "int", nullable: false),
                    Hash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthorizationSchema", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RoleAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ObjectId = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    ObjectType = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                    RoleCode = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                    SubjectId = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleAssignments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SchemaPaths",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntityType = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false),
                    RoleCode = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                    SchemaId = table.Column<int>(type: "int", nullable: false),
                    Steps = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", nullable: false)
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
                name: "IX_SchemaPaths_RoleCode_Number",
                table: "SchemaPaths",
                columns: new[] { "RoleCode", "Number" });

            migrationBuilder.CreateIndex(
                name: "IX_SchemaPaths_SchemaId",
                table: "SchemaPaths",
                column: "SchemaId");
        }
    }
}
