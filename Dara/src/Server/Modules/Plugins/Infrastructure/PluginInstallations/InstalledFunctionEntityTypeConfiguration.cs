using Dara.Server.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Server.Modules.Plugins.Infrastructure.PluginInstallations;

public class InstalledFunctionEntityTypeConfiguration : IEntityTypeConfiguration<InstalledFunction>
{
    public void Configure(EntityTypeBuilder<InstalledFunction> builder)
    {
        builder.ToTable(InstalledFunction.DbTableName);

        builder.HasKey(f => f.Id);
    }
}
