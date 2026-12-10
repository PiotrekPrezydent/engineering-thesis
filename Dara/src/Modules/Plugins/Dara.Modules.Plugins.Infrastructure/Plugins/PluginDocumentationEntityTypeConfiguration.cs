using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.DataAccess.Json;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Plugins.Infrastructure.Plugins;

// an edit is a new row, so the texts are one json column
public class PluginDocumentationEntityTypeConfiguration : IEntityTypeConfiguration<PluginDocumentation>
{
    public void Configure(EntityTypeBuilder<PluginDocumentation> builder)
    {
        builder.ToTable(PluginDocumentation.DbTableName);

        builder.HasKey(d => d.Id);
        // a documentation added to a loaded plugin is an insert, not an update of an unknown row
        builder.Property(d => d.Id).ValueGeneratedNever();

        // no foreign key: the plugin already deletes both, a second cascade path is an error in sql server
        builder.Property(d => d.ReleaseId).IsRequired();

        builder.Property(d => d.Methods).HasJsonConversion();
    }
}
