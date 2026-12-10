using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Plugins.Infrastructure.Plugins;

// releases and documentations have tables of their own, the domain keeps no id of the plugin in them
public class PluginEntityTypeConfiguration : IEntityTypeConfiguration<Plugin>
{
    public void Configure(EntityTypeBuilder<Plugin> builder)
    {
        builder.ToTable(Plugin.DbTableName);

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.OwnerId).IsRequired();
        builder.Property(p => p.CurrentReleaseId).IsRequired();
        builder.Property(p => p.CurrentDocumentationId).IsRequired();
        builder.HasIndex(p => new { p.ServerId, p.OwnerId });
        builder.Ignore(p => p.CurrentRelease);

        // a server with files of releases cannot go
        builder.HasOne<FileStorageServer>()
            .WithMany()
            .HasForeignKey(p => p.ServerId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(p => p.Releases)
            .WithOne()
            .HasForeignKey("PluginId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Releases)
            .HasField("_releases")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(p => p.Documentations)
            .WithOne()
            .HasForeignKey("PluginId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Documentations)
            .HasField("_documentations")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // concurrency token, the domain does not know it; a new release or documentation changes the row too
        builder.Property<byte[]>("RowVersion").IsRowVersion();
    }
}
