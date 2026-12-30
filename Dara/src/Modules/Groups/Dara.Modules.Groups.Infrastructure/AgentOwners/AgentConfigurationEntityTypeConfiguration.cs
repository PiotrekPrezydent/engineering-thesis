using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentOwners.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Groups.Infrastructure.AgentOwners;

internal class AgentConfigurationEntityTypeConfiguration : IEntityTypeConfiguration<AgentConfiguration>
{
    public void Configure(EntityTypeBuilder<AgentConfiguration> builder)
    {
        builder.ToTable(AgentConfiguration.DbTableName);

        // added to an owner already read, so the domain gives the id
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Name).HasMaxLength(AgentSettingNameMustBeValidRule.MaxLength).IsRequired();
        builder.Property(c => c.ProviderName).HasMaxLength(ModelProviderMustBeValidRule.MaxLength).IsRequired();
        builder.Property(c => c.ModelName).HasMaxLength(ModelNameMustBeValidRule.MaxLength).IsRequired();
        // no length here: one saved before its limit stays whole
        builder.Property(c => c.SystemPrompt).IsRequired();

        // no foreign key to the key: both are deleted with the owner, and a second cascade path to one table is an error of sql
        // server; the owner does not let a key in use go
        builder.Property(c => c.ApiKeyId);
        builder.Property(c => c.Endpoint);
    }
}
