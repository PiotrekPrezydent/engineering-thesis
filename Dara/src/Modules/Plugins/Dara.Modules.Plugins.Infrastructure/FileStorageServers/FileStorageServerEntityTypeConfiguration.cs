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
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.OwnerId).IsRequired();
        builder.HasIndex(s => s.OwnerId);
        // at most one default server; the in-memory provider does not check it
        builder.HasIndex(s => s.IsDefault).IsUnique().HasFilter("[IsDefault] = 1");
        builder.Property(s => s.EncryptedAuthConfig)
            .HasConversion(authConfig => authConfig!.CipherText, cipherText => new EncryptedAuthConfig(cipherText));
        builder.Ignore(s => s.HasAuthConfig);

        // concurrency token, the domain does not know it
        builder.Property<byte[]>("RowVersion").IsRowVersion();
    }
}
