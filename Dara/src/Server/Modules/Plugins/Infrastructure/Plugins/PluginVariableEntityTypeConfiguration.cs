using Dara.Server.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Server.Modules.Plugins.Infrastructure.Plugins;

public class PluginVariableEntityTypeConfiguration : IEntityTypeConfiguration<PluginVariable>
{
    public void Configure(EntityTypeBuilder<PluginVariable> builder)
    {
        builder.ToTable(PluginVariable.DbTableName);

        builder.HasKey(v => v.Id);

        builder.Property(v => v.Type).HasJsonConversion();
    }
}
