using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;
using Dara.Modules.Identity.Domain.UserSessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Identity.Infrastructure.UserSessions;

internal class UserSessionEntityTypeConfiguration : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> builder)
    {
        builder.ToTable(UserSession.DbTableName);

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        // one session per client
        builder.Property(s => s.ClientId).IsRequired();
        builder.HasIndex(s => s.ClientId).IsUnique();

        builder.Property(s => s.UserId).IsRequired();
        builder.HasIndex(s => s.UserId);

        // concurrency token: every change of the refresh tokens changes this row too, so of two parallel refreshes one
        // fails to save
        builder.Property<byte[]>("RowVersion").IsRowVersion();
        builder.HasRevisionOfChildren();

        builder.OwnsMany(s => s.Tokens, tokens =>
        {
            tokens.ToTable("UserSessionRefreshTokens");
            tokens.WithOwner().HasForeignKey("SessionId");
            tokens.HasKey(t => t.Id);
            // the domain sets the id, so a new token is an insert, not an update of an unknown row
            tokens.Property(t => t.Id).ValueGeneratedNever();
            tokens.Property(t => t.TokenHash).IsRequired();
            tokens.HasIndex(t => t.TokenHash);
        });
        builder.Navigation(s => s.Tokens).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(s => s.IsEnded);
        builder.Ignore(s => s.IsRevoked);
    }
}
