using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Plugins.Infrastructure.FileStorageServers;

public class FileStorageServerEntityTypeConfiguration : IEntityTypeConfiguration<FileStorageServer>
{
    public void Configure(EntityTypeBuilder<FileStorageServer> builder)
    {
        builder.ToTable(FileStorageServer.DbTableName);

        builder.HasKey(s => s.Id);

        // at most one default server
        builder.HasIndex(s => s.IsDefault).IsUnique().HasFilter("[IsDefault] = 1");
    }
}
