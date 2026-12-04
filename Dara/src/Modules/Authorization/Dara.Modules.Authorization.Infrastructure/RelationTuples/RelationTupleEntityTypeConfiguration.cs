using Dara.Modules.Authorization.Domain.RelationTuples;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

public class RelationTupleEntityTypeConfiguration : IEntityTypeConfiguration<RelationTuple>
{
    // codes and ids are ascii: the key of five columns stays far below the 900 bytes of an index of SQL Server
    public const int TypeLength = 128;
    public const int IdLength = 64;
    public const int RelationLength = 64;

    public void Configure(EntityTypeBuilder<RelationTuple> builder)
    {
        builder.ToTable("RelationTuples");

        builder.HasKey(t => new { t.ObjectType, t.ObjectId, t.Relation, t.SubjectType, t.SubjectId });
        builder.Property(t => t.ObjectType).HasMaxLength(TypeLength).IsUnicode(false);
        builder.Property(t => t.ObjectId).HasMaxLength(IdLength).IsUnicode(false);
        builder.Property(t => t.Relation).HasMaxLength(RelationLength).IsUnicode(false);
        builder.Property(t => t.SubjectType).HasMaxLength(TypeLength).IsUnicode(false);
        builder.Property(t => t.SubjectId).HasMaxLength(IdLength).IsUnicode(false);

        // the key serves the steps of the paths (object, relation -> subjects); the reverse index serves the removal of
        // an entity as a subject and later the lists of objects of a caller
        builder.HasIndex(t => new { t.SubjectType, t.SubjectId, t.Relation, t.ObjectType });
    }
}
