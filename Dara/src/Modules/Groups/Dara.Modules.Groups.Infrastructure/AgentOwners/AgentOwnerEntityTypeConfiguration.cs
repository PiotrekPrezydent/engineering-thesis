using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;
using Dara.Modules.Groups.Domain.AgentOwners;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Groups.Infrastructure.AgentOwners;

// keys and configurations have tables of their own, the domain keeps no id of the owner in them
internal class AgentOwnerEntityTypeConfiguration : IEntityTypeConfiguration<AgentOwner>
{
    public void Configure(EntityTypeBuilder<AgentOwner> builder)
    {
        builder.ToTable(AgentOwner.DbTableName);

        // the id of the account from identity
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();

        builder.HasMany(o => o.ApiKeys)
            .WithOne()
            .HasForeignKey("AgentOwnerId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(o => o.ApiKeys)
            .HasField("_apiKeys")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(o => o.Configurations)
            .WithOne()
            .HasForeignKey("AgentOwnerId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(o => o.Configurations)
            .HasField("_configurations")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // concurrency token, the domain does not know it; the row has only the id, so the revision makes every change of a key or
        // a configuration write it, and a key cannot be removed while a new configuration takes it
        builder.Property<byte[]>("RowVersion").IsRowVersion();
        builder.HasRevisionOfChildren();
    }
}
