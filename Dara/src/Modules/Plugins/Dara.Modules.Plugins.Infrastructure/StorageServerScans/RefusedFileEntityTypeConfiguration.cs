using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Plugins.Domain.StorageServerScans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Plugins.Infrastructure.StorageServerScans;

// the key and the hashes are the words of a foreign server, so they have no limit here a scan could break
internal class RefusedFileEntityTypeConfiguration : IEntityTypeConfiguration<RefusedFile>
{
    public void Configure(EntityTypeBuilder<RefusedFile> builder)
    {
        builder.ToTable(RefusedFile.DbTableName);

        builder.HasKey(f => f.Id);
        // a file added to a loaded scan is an insert, not an update of an unknown row
        builder.Property(f => f.Id).ValueGeneratedNever();

        builder.Property(f => f.Reason).HasMaxLength(RefusedFile.MaxReasonLength);
        builder.Ignore(f => f.File);
    }
}
