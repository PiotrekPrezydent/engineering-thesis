using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Infrastructure.Persistence.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Groups.Infrastructure.GroupMessages;

internal class GroupMessageEntityTypeConfiguration : IEntityTypeConfiguration<GroupMessage>
{
    public void Configure(EntityTypeBuilder<GroupMessage> builder)
    {
        builder.ToTable(GroupMessage.DbTableName);

        // a recorded message has the id of the event it comes from
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.Channel).HasConversion<string>();

        // the same json as in the queue: the kind comes from the attributes of the domain types
        builder.Property(m => m.Author).HasJsonConversion(GroupsJson.Columns).IsRequired();
        builder.Property(m => m.Content).HasJsonConversion(GroupsJson.Columns).IsRequired();

        // pages of a channel go from the newest, the id breaks ties of one time
        builder.HasIndex(m => new { m.GroupId, m.Channel, m.SentAt, m.Id });

        // the group is deleted softly, so its messages never go with it
        builder.HasOne<Group>()
            .WithMany()
            .HasForeignKey(m => m.GroupId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
