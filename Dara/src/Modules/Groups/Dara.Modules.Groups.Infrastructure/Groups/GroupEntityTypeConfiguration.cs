using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Groups.Rules;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Groups.Infrastructure.Groups;

internal class GroupEntityTypeConfiguration : IEntityTypeConfiguration<Group>
{
    public void Configure(EntityTypeBuilder<Group> builder)
    {
        builder.ToTable(Group.DbTableName);

        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).ValueGeneratedNever();

        builder.Property(g => g.Name).HasMaxLength(GroupNameMustBeValidRule.MaxLength).IsRequired();
        builder.Property(g => g.OwnerId).IsRequired();

        // a json list of ids in one column, the groups of a member are found with Contains
        builder.PrimitiveCollection(g => g.MemberIds)
            .IsRequired()
            .ElementType(e => e.HasConversion<StronglyTypedIdConverter<MemberId>>());

        // the code is replaced whole, its columns stay in the table of the group
        builder.OwnsOne(g => g.JoinCode, code =>
        {
            code.Property(c => c.Value).IsRequired();
            code.Property(c => c.ExpiresAt);
        });
        builder.Navigation(g => g.JoinCode).IsRequired();

        // no foreign key: the configuration is a part of another aggregate
        builder.Property(g => g.AgentConfigurationId);

        // soft delete, messages and runs still point at the group
        builder.Property(g => g.DeletedAt);

        // concurrency token, the domain does not know it; two parallel joins must not both win
        builder.Property<byte[]>("RowVersion").IsRowVersion();
    }
}
