using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Groups.Infrastructure.Members;

internal class MemberEntityTypeConfiguration : IEntityTypeConfiguration<Member>
{
    public void Configure(EntityTypeBuilder<Member> builder)
    {
        builder.ToTable(Member.DbTableName);

        // the id of the client from identity
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.UserId).IsRequired();
        builder.Property(m => m.Kind).HasConversion<string>();
        builder.Property(m => m.Name).IsRequired();
        builder.Property(m => m.IsRevoked);
        builder.Ignore(m => m.IsRegistered);

        // required, so an installation removed from the list is deleted, not left behind without its member
        builder.HasMany(m => m.Installations)
            .WithOne()
            .HasForeignKey("MemberId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(m => m.Installations)
            .HasField("_installations")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
