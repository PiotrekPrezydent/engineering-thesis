using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Identity.Infrastructure.Clients;

// the open login code is kept in the row of the client
public class ClientEntityTypeConfiguration : IEntityTypeConfiguration<Client>
{
    public void Configure(EntityTypeBuilder<Client> builder)
    {
        builder.ToTable(Client.DbTableName);

        builder.HasKey(c => c.Id);
        // the domain sets the id, so a new client is an insert, not an update of an unknown row
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.UserId).IsRequired();
        builder.HasIndex(c => c.UserId);
        // one main client per account; the in-memory provider does not check it
        builder.HasIndex(c => c.UserId, "IX_Clients_UserId_IsMain").IsUnique().HasFilter("[IsMain] = 1");
        builder.Property(c => c.Kind).HasConversion<string>();
        builder.Property(c => c.Name).HasMaxLength(ClientNameMustBeValidRule.MaxLength).IsRequired();
        builder.Property(c => c.DeviceType).HasConversion<string>();
        // concurrency token, the domain does not know it
        builder.Property<byte[]>("RowVersion").IsRowVersion();
        builder.Ignore(c => c.IsRevoked);

        // at most one open code
        builder.OwnsOne(c => c.LoginCode, code =>
        {
            code.Property(c => c.Id).HasColumnName("LoginCodeId");
            code.Property(c => c.Hash).HasColumnName("LoginCodeHash").IsRequired();
            code.Property(c => c.IssuedAt).HasColumnName("LoginCodeIssuedAt");
            code.Property(c => c.ExpiresAt).HasColumnName("LoginCodeExpiresAt");
            code.HasIndex(c => c.Hash);
        });
    }
}
