using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Infrastructure.Persistence.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Groups.Infrastructure.Members;

internal class MemberInstallationEntityTypeConfiguration : IEntityTypeConfiguration<MemberInstallation>
{
    public void Configure(EntityTypeBuilder<MemberInstallation> builder)
    {
        builder.ToTable(MemberInstallation.DbTableName);

        // the id of the installation from plugins, added to a member already read
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.Sequence);

        // the type is recursive and polymorphic, so the tools with their parameters and results are one json column
        builder.Property(i => i.Tools)
            .HasJsonConversion(TypeDescriptorPolymorphism.JsonOptions)
            .IsRequired();
    }
}
