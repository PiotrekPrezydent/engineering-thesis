using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.ClientRegistrationCodes;
using Dara.Modules.Identity.Domain.Users.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Identity.Infrastructure.Users;

// the open registration codes are owned by the account; its clients are their own aggregate (Client)
internal class UserEntityTypeConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable(User.DbTableName);

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();

        builder.Property(u => u.Login).HasMaxLength(LoginMustHaveValidFormatRule.MaxLength).IsRequired();
        builder.Property(u => u.Email).HasMaxLength(EmailMustHaveValidFormatRule.MaxLength).IsRequired();
        builder.Property(u => u.NormalizedEmail).HasMaxLength(EmailMustHaveValidFormatRule.MaxLength).IsRequired();
        builder.Property(u => u.PasswordHash).IsRequired();

        // the domain asks first and answers with a reason; the indexes stop two registrations at the same moment
        builder.HasIndex(u => u.Login).IsUnique();
        builder.HasIndex(u => u.NormalizedEmail).IsUnique();

        // concurrency token: of a sign-in and a change of the password at the same time only one is saved; the codes have rows of
        // their own and a used one is deleted once, so they do not need it
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        builder.OwnsMany(u => u.ClientRegistrationCodes, codes =>
        {
            codes.ToTable(ClientRegistrationCode.DbTableName);
            codes.WithOwner().HasForeignKey("UserId");
            codes.HasKey(c => c.Id);
            codes.Property(c => c.Id).ValueGeneratedNever();
            codes.Property(c => c.Hash).IsRequired();
            codes.HasIndex(c => c.Hash);
        });
        builder.Navigation(u => u.ClientRegistrationCodes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
