using Dara.Server.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Server.Modules.Plugins.Infrastructure.Plugins;

// releases and variables have ids and tables of their own, documentation is owned and keyed by the function name
public class PluginEntityTypeConfiguration : IEntityTypeConfiguration<Plugin>
{
    public void Configure(EntityTypeBuilder<Plugin> builder)
    {
        builder.ToTable(Plugin.DbTableName);

        builder.HasKey(p => p.Id);
        builder.HasIndex(p => p.CollectionId);
        builder.Ignore(p => p.CurrentRelease);

        builder.HasMany(p => p.Releases)
            .WithOne()
            .HasForeignKey("PluginId")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Releases)
            .HasField("_releases")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(p => p.Variables)
            .WithOne()
            .HasForeignKey("PluginId")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Variables)
            .HasField("_variables")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsMany(p => p.Documentation, documentation =>
        {
            documentation.ToTable(FunctionDocumentation.DbTableName);
            documentation.WithOwner().HasForeignKey("PluginId");
            documentation.HasKey("PluginId", nameof(FunctionDocumentation.FunctionName));

            documentation.Property(d => d.Parameters)
                .HasField("_parameters")
                .UsePropertyAccessMode(PropertyAccessMode.Field)
                .HasJsonConversion();
        });
        builder.Navigation(p => p.Documentation)
            .HasField("_documentation")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
