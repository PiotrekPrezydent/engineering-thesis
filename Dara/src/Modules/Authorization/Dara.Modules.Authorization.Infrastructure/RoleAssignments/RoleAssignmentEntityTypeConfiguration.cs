using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Authorization.Domain.RoleAssignments;
using Dara.Modules.Authorization.Infrastructure.RelationTuples;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Authorization.Infrastructure.RoleAssignments;

public class RoleAssignmentEntityTypeConfiguration : IEntityTypeConfiguration<RoleAssignment>
{
    public void Configure(EntityTypeBuilder<RoleAssignment> builder)
    {
        builder.ToTable(RoleAssignment.DbTableName);

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.SubjectId).HasMaxLength(RelationTupleEntityTypeConfiguration.IdLength).IsUnicode(false).IsRequired();
        builder.Property(a => a.RoleCode).HasMaxLength(RelationTupleEntityTypeConfiguration.TypeLength).IsUnicode(false).IsRequired();
        builder.Property(a => a.ObjectType).HasMaxLength(RelationTupleEntityTypeConfiguration.TypeLength).IsUnicode(false).IsRequired();
        builder.Property(a => a.ObjectId).HasMaxLength(RelationTupleEntityTypeConfiguration.IdLength).IsUnicode(false).IsRequired();

        // one role once per client and entity; a check reads by client, a removed entity by its id
        builder.HasIndex(a => new { a.SubjectId, a.RoleCode, a.ObjectId }).IsUnique();
        builder.HasIndex(a => new { a.ObjectType, a.ObjectId });
    }
}
