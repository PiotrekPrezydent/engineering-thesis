using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentOwners.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Groups.Infrastructure.AgentOwners;

internal class ApiKeyEntityTypeConfiguration : IEntityTypeConfiguration<ApiKey>
{
    private const string TableName = "AgentApiKeys";

    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.ToTable(TableName);

        // added to an owner already read, so the domain gives the id
        builder.HasKey(k => k.Id);
        builder.Property(k => k.Id).ValueGeneratedNever();

        builder.Property(k => k.Name).HasMaxLength(AgentSettingNameMustBeValidRule.MaxLength).IsRequired();
        builder.Property(k => k.ProviderName).HasMaxLength(ModelProviderMustBeValidRule.MaxLength).IsRequired();

        // only the cipher text, the plain key is never stored
        builder.Property(k => k.EncryptedKey)
            .HasConversion(key => key.CipherText, cipherText => new EncryptedApiKey(cipherText))
            .IsRequired();
    }
}
