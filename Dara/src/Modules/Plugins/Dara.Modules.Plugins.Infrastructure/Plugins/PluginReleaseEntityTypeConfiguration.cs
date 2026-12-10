using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.DataAccess.Json;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Infrastructure.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Plugins.Infrastructure.Plugins;

// signatures never change, so they are one json column
public class PluginReleaseEntityTypeConfiguration : IEntityTypeConfiguration<PluginRelease>
{
    // sha-256 as hex
    private const int HashLength = 64;

    public void Configure(EntityTypeBuilder<PluginRelease> builder)
    {
        builder.ToTable(PluginRelease.DbTableName);

        builder.HasKey(r => r.Id);
        // a release added to a loaded plugin is an insert, not an update of an unknown row
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Hash).HasMaxLength(HashLength).IsUnicode(false);
        builder.HasIndex(r => r.Hash);

        builder.Property(r => r.Methods).HasJsonConversion(TypeDescriptorPolymorphism.JsonOptions);
    }
}
