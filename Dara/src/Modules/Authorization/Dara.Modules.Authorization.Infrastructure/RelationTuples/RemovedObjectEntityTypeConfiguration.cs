using Dara.Modules.Authorization.Domain.RelationTuples;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

internal class RemovedObjectEntityTypeConfiguration : IEntityTypeConfiguration<RemovedObject>
{
    public void Configure(EntityTypeBuilder<RemovedObject> builder)
    {
        builder.ToTable("RemovedObjects");

        builder.HasKey(o => new { o.ObjectType, o.ObjectId });
        builder.Property(o => o.ObjectType).HasMaxLength(RelationTupleEntityTypeConfiguration.TypeLength).IsUnicode(false);
        builder.Property(o => o.ObjectId).HasMaxLength(RelationTupleEntityTypeConfiguration.IdLength).IsUnicode(false);
    }
}
