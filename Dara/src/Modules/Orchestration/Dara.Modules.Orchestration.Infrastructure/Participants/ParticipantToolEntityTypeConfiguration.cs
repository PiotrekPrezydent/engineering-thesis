using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Orchestration.Domain.Participants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Orchestration.Infrastructure.Participants;

public class ParticipantToolEntityTypeConfiguration : IEntityTypeConfiguration<ParticipantTool>
{
    public void Configure(EntityTypeBuilder<ParticipantTool> builder)
    {
        builder.ToTable(ParticipantTool.DbTableName);

        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.InstallationId);

        // the type is recursive and polymorphic, so parameters and the result are json columns
        builder.Property(x => x.Parameters).HasJsonConversion();
        builder.Property(x => x.Returns).HasJsonConversion();
    }
}
