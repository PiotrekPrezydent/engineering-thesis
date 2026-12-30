using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Infrastructure.Persistence.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Plugins.Infrastructure.PluginInstallations;

internal class PluginInstallationEntityTypeConfiguration : IEntityTypeConfiguration<PluginInstallation>
{
    // two parallel installs of one plugin break it, the http host knows it by this name
    public const string OnePluginPerSubscriberIndex = "IX_PluginInstallations_SubscriberId_PluginId";

    public void Configure(EntityTypeBuilder<PluginInstallation> builder)
    {
        builder.ToTable(PluginInstallation.DbTableName);

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.PluginId).IsRequired();
        builder.Property(i => i.SubscriberId).IsRequired();
        builder.Property(i => i.TargetReleaseId).IsRequired();
        builder.Property(i => i.TargetDocumentationId).IsRequired();
        builder.Property(i => i.FailureReason).HasMaxLength(PluginInstallation.MaxFailureReasonLength);
        builder.HasIndex(i => new { i.SubscriberId, i.PluginId }).IsUnique().HasDatabaseName(OnePluginPerSubscriberIndex);
        builder.HasIndex(i => i.PluginId);
        builder.Ignore(i => i.Status);

        // the attributes of the setting give the kinds
        builder.Property(i => i.Settings).HasJsonConversion(PluginsJson.Columns);

        // concurrency token, the domain does not know it
        builder.Property<byte[]>("RowVersion").IsRowVersion();
    }
}
