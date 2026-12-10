using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

// the last SourceSequence of a module for one key: a tuple (group:g1#member@member:c7) or a removed object (group:g1)
public class AppliedFact
{
    public required string Module { get; init; }
    public required string Key { get; init; }
    public long SourceSequence { get; set; }
}

public class AppliedFactEntityTypeConfiguration : IEntityTypeConfiguration<AppliedFact>
{
    public void Configure(EntityTypeBuilder<AppliedFact> builder)
    {
        builder.ToTable("AppliedFacts");

        // together below the 900 bytes of a key of SQL Server
        builder.HasKey(f => new { f.Module, f.Key });
        builder.Property(f => f.Module).HasMaxLength(64).IsUnicode(false);
        builder.Property(f => f.Key).HasMaxLength(512).IsUnicode(false);
    }
}
