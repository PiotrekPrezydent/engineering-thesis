using Dara.Server.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Server.Modules.Plugins.Infrastructure.PluginInstallations;

// the version is the concurrency token, so two changes of one installation never publish the same version
public class PluginInstallationEntityTypeConfiguration : IEntityTypeConfiguration<PluginInstallation>
{
    public void Configure(EntityTypeBuilder<PluginInstallation> builder)
    {
        builder.ToTable(PluginInstallation.DbTableName);

        builder.HasKey(i => i.Id);
        builder.HasIndex(i => new { i.ClientId, i.PluginId }).IsUnique();
        builder.HasIndex(i => i.PluginId);
        builder.Ignore(i => i.Status);

        builder.Property(i => i.Version).IsConcurrencyToken();

        builder.HasMany(i => i.Functions)
            .WithOne()
            .HasForeignKey("PluginInstallationId")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(i => i.Functions)
            .HasField("_functions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Property(i => i.VariableValues)
            .HasField("_variableValues")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasJsonConversion();
    }
}
