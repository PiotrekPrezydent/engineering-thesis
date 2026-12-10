using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Groups.Domain.AgentOwners;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Groups.Infrastructure.AgentOwners;

// keys and configurations have tables of their own, the domain keeps no id of the owner in them
public class AgentOwnerEntityTypeConfiguration : IEntityTypeConfiguration<AgentOwner>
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

        // concurrency token, the domain does not know it; a new key or configuration changes the row too
        builder.Property<byte[]>("RowVersion").IsRowVersion();
    }
}
