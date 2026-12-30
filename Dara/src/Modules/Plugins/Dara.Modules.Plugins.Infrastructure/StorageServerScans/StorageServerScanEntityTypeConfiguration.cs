using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.StorageServerScans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Plugins.Infrastructure.StorageServerScans;

// a row next to the row of the server, with the same id
internal class StorageServerScanEntityTypeConfiguration : IEntityTypeConfiguration<StorageServerScan>
{
    public void Configure(EntityTypeBuilder<StorageServerScan> builder)
    {
        builder.ToTable(StorageServerScan.DbTableName);

        builder.HasKey(s => s.ServerId);
        builder.Property(s => s.ServerId).ValueGeneratedNever();
        builder.HasOne<FileStorageServer>()
            .WithOne()
            .HasForeignKey<StorageServerScan>(s => s.ServerId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Ignore(s => s.IsRunning);

        builder.HasMany(s => s.RefusedFiles)
            .WithOne()
            .HasForeignKey("ServerId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.RefusedFiles)
            .HasField("_refusedFiles")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // concurrency token, the domain does not know it; a new refused file changes the counts of the row too
        builder.Property<byte[]>("RowVersion").IsRowVersion();
    }
}
