using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Dara.Modules.Groups.Infrastructure.Persistence.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Groups.Infrastructure.MemberToolCalls;

internal class MemberToolCallEntityTypeConfiguration : IEntityTypeConfiguration<MemberToolCall>
{
    public void Configure(EntityTypeBuilder<MemberToolCall> builder)
    {
        builder.ToTable(MemberToolCall.DbTableName);

        // the id comes from the step of the plan
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Status).HasConversion<string>();
        builder.Ignore(c => c.IsWaiting);

        // the method in columns of the call table, its result type as json
        builder.OwnsOne(c => c.Tool, tool =>
        {
            tool.Property(t => t.InstallationId).IsRequired();
            tool.Property(t => t.MethodKey).IsRequired();
            tool.Property(t => t.Returns).HasJsonConversion(TypeDescriptorPolymorphism.JsonOptions);
        });
        builder.Navigation(c => c.Tool).IsRequired();

        builder.Property(c => c.Arguments).HasJsonConversion().IsRequired();

        // the inbox of a device, the calls without an answer in time and the calls of a run
        builder.HasIndex(c => new { c.MemberId, c.Status });
        builder.HasIndex(c => new { c.Status, c.CreatedAt });
        builder.HasIndex(c => c.AgentRunId);

        // concurrency token, the domain does not know it; a call ends once even when the device and the time limit meet
        builder.Property<byte[]>("RowVersion").IsRowVersion();
    }
}
