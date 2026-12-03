using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Plugins.Infrastructure.Plugins;

// signatures never change, so they are one json column
public class PluginReleaseEntityTypeConfiguration : IEntityTypeConfiguration<PluginRelease>
{
    public void Configure(EntityTypeBuilder<PluginRelease> builder)
    {
        builder.ToTable(PluginRelease.DbTableName);

        builder.HasKey(r => r.Id);
        builder.HasIndex(r => r.Hash);

        builder.Property(r => r.Functions).HasJsonConversion();
        builder.Ignore(r => r.ObjectKey);

        // a server with files of releases cannot go
        builder.HasOne<FileStorageServer>()
            .WithMany()
            .HasForeignKey(r => r.FileStorageServerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
