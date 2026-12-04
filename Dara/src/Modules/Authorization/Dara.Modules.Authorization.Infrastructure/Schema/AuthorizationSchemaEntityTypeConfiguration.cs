using Dara.Modules.Authorization.Domain.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Authorization.Infrastructure.Schema;

public class AuthorizationSchemaEntityTypeConfiguration : IEntityTypeConfiguration<AuthorizationSchema>
{
    public void Configure(EntityTypeBuilder<AuthorizationSchema> builder)
    {
        builder.ToTable("AuthorizationSchema");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Hash).HasMaxLength(64).IsUnicode(false).IsRequired();
        builder.Property(s => s.Content).IsRequired();

        // required: a path left out of a replaced schema is deleted, not orphaned
        builder.HasMany(s => s.Paths).WithOne().HasForeignKey("SchemaId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Paths).HasField("_paths").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public class SchemaPathEntityTypeConfiguration : IEntityTypeConfiguration<SchemaPath>
{
    public void Configure(EntityTypeBuilder<SchemaPath> builder)
    {
        builder.ToTable("SchemaPaths");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.RoleCode).HasMaxLength(128).IsUnicode(false).IsRequired();
        builder.Property(p => p.EntityType).HasMaxLength(128).IsUnicode(false).IsRequired();
        builder.Property(p => p.Text).IsRequired();
        builder.Property(p => p.Steps).IsRequired();

        builder.HasIndex(p => new { p.RoleCode, p.Number });
    }
}
