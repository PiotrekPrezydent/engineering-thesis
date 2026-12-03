using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.PluginCollections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Plugins.Infrastructure.PluginCollections;

public class PluginCollectionEntityTypeConfiguration : IEntityTypeConfiguration<PluginCollection>
{
    public void Configure(EntityTypeBuilder<PluginCollection> builder)
    {
        builder.ToTable(PluginCollection.DbTableName);

        builder.HasKey(c => c.Id);
        builder.HasIndex(c => c.IsDefault);

        builder.HasOne<FileStorageServer>()
            .WithMany()
            .HasForeignKey(c => c.FileStorageServerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
