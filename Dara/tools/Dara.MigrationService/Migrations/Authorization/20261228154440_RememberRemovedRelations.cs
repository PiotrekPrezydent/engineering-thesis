using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dara.MigrationService.Migrations.Authorization
{
    /// <inheritdoc />
    public partial class RememberRemovedRelations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RelationTuples_ObjectType_ObjectId_Relation_SubjectType_SubjectId_SubjectRelation",
                table: "RelationTuples");

            migrationBuilder.DropIndex(
                name: "IX_RelationTuples_SubjectType_SubjectId_Relation_ObjectType",
                table: "RelationTuples");

            // until now a relation taken away was deleted, so every saved one is active
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "RelationTuples",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<long>(
                name: "SourceSequence",
                table: "RelationTuples",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "RemovedObjects",
                columns: table => new
                {
                    ObjectType = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                    ObjectId = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RemovedObjects", x => new { x.ObjectType, x.ObjectId });
                });

            migrationBuilder.CreateIndex(
                name: "IX_RelationTuples_ObjectType_ObjectId_Relation_SubjectType_SubjectId_SubjectRelation",
                table: "RelationTuples",
                columns: new[] { "ObjectType", "ObjectId", "Relation", "SubjectType", "SubjectId", "SubjectRelation" },
                unique: true)
                .Annotation("SqlServer:Include", new[] { "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_RelationTuples_SubjectType_SubjectId_Relation_ObjectType",
                table: "RelationTuples",
                columns: new[] { "SubjectType", "SubjectId", "Relation", "ObjectType" })
                .Annotation("SqlServer:Include", new[] { "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // without the column they would give the permissions back
            migrationBuilder.Sql("DELETE FROM RelationTuples WHERE IsActive = 0");

            migrationBuilder.DropTable(
                name: "RemovedObjects");

            migrationBuilder.DropIndex(
                name: "IX_RelationTuples_ObjectType_ObjectId_Relation_SubjectType_SubjectId_SubjectRelation",
                table: "RelationTuples");

            migrationBuilder.DropIndex(
                name: "IX_RelationTuples_SubjectType_SubjectId_Relation_ObjectType",
                table: "RelationTuples");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "RelationTuples");

            migrationBuilder.DropColumn(
                name: "SourceSequence",
                table: "RelationTuples");

            migrationBuilder.CreateIndex(
                name: "IX_RelationTuples_ObjectType_ObjectId_Relation_SubjectType_SubjectId_SubjectRelation",
                table: "RelationTuples",
                columns: new[] { "ObjectType", "ObjectId", "Relation", "SubjectType", "SubjectId", "SubjectRelation" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RelationTuples_SubjectType_SubjectId_Relation_ObjectType",
                table: "RelationTuples",
                columns: new[] { "SubjectType", "SubjectId", "Relation", "ObjectType" });
        }
    }
}
