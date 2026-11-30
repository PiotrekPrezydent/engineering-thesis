using Dara.Server.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Server.Modules.Plugins.Infrastructure.Plugins;

// signatures never change, so they are one json column
public class PluginReleaseEntityTypeConfiguration : IEntityTypeConfiguration<PluginRelease>
{
    public void Configure(EntityTypeBuilder<PluginRelease> builder)
    {
        builder.ToTable(PluginRelease.DbTableName);

        builder.HasKey(r => r.Id);
        builder.HasIndex(r => r.Hash);

        builder.Property(r => r.Functions).HasJsonConversion();
    }
}
