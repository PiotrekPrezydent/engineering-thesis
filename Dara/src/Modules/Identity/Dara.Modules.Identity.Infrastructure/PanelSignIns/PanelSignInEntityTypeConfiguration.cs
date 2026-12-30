using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Identity.Domain.PanelSignIns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Identity.Infrastructure.PanelSignIns;

// no concurrency token: parallel requests of the panel only move LastUsedAt, and ef saves only the changed columns, so a
// sign-out is never lost
internal class PanelSignInEntityTypeConfiguration : IEntityTypeConfiguration<PanelSignIn>
{
    public void Configure(EntityTypeBuilder<PanelSignIn> builder)
    {
        builder.ToTable(PanelSignIn.DbTableName);

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.UserId).IsRequired();
        builder.HasIndex(s => s.UserId);

        builder.Property(s => s.MainClientId).IsRequired();
    }
}
