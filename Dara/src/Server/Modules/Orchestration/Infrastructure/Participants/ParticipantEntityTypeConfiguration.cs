using Dara.Server.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Server.Modules.Orchestration.Infrastructure.Participants;

public class ParticipantEntityTypeConfiguration : IEntityTypeConfiguration<Participant>
{
    public void Configure(EntityTypeBuilder<Participant> builder)
    {
        builder.ToTable(Participant.DbTableName);

        builder.HasKey(x => x.Id);

        // required, so a tool removed from the list is deleted, not left behind without its participant (a function
        // switched on again comes back with the same id)
        builder.HasMany(x => x.Tools)
            .WithOne()
            .HasForeignKey("ParticipantId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Tools)
            .HasField("_tools")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Property(x => x.IsRevoked);

        builder.Property(x => x.AppliedVersions)
            .HasField("_appliedVersions")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasJsonConversion();
    }
}
