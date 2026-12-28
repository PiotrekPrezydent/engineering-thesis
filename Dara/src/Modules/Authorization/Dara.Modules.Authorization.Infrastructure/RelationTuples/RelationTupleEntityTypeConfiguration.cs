using Dara.Modules.Authorization.Domain.RelationTuples;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

public class RelationTupleEntityTypeConfiguration : IEntityTypeConfiguration<RelationTuple>
{
    // names and ids are ascii: the index of six columns stays far below the 1700 bytes of SQL Server
    public const int TypeLength = 128;
    public const int IdLength = 64;
    private const int RelationLength = 64;

    public void Configure(EntityTypeBuilder<RelationTuple> builder)
    {
        builder.ToTable("RelationTuples");

        builder.HasKey(t => t.Id);
        // the domain sets the id, so a new tuple is an insert, not an update of an unknown row
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.ObjectType).HasMaxLength(TypeLength).IsUnicode(false);
        builder.Property(t => t.ObjectId).HasMaxLength(IdLength).IsUnicode(false);
        builder.Property(t => t.Relation).HasMaxLength(RelationLength).IsUnicode(false);
        builder.Property(t => t.SubjectType).HasMaxLength(TypeLength).IsUnicode(false);
        builder.Property(t => t.SubjectId).HasMaxLength(IdLength).IsUnicode(false);
        builder.Property(t => t.SubjectRelation).HasMaxLength(RelationLength).IsUnicode(false);

        // a tuple exists once; also serves the checks (object, relation -> subjects). Without HasFilter(null) ef skips the
        // rows with a null SubjectRelation, so almost all of them; the in-memory provider does not check it
        builder.HasIndex(t => new { t.ObjectType, t.ObjectId, t.Relation, t.SubjectType, t.SubjectId, t.SubjectRelation })
            .IsUnique()
            .HasFilter(null)
            .IncludeProperties(t => t.IsActive);

        // the lists of the relations of a caller
        builder.HasIndex(t => new { t.SubjectType, t.SubjectId, t.Relation, t.ObjectType })
            .IncludeProperties(t => t.IsActive);
    }
}
