using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Plugins.Infrastructure.PluginInstallations;

public class InstalledFunctionEntityTypeConfiguration : IEntityTypeConfiguration<InstalledFunction>
{
    public void Configure(EntityTypeBuilder<InstalledFunction> builder)
    {
        builder.ToTable(InstalledFunction.DbTableName);

        builder.HasKey(f => f.Id);
    }
}
