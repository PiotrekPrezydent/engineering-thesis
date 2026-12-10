using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.DataAccess.Json;
using Dara.Modules.Authorization.Infrastructure.RelationTuples;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Authorization.Infrastructure.Persistence.Schema;

public class AccessResourceRowEntityTypeConfiguration : IEntityTypeConfiguration<AccessResourceRow>
{
    public void Configure(EntityTypeBuilder<AccessResourceRow> builder)
    {
        builder.ToTable("AccessResources");

        builder.HasKey(r => r.Name);
        builder.Property(r => r.Name).HasMaxLength(RelationTupleEntityTypeConfiguration.TypeLength).IsUnicode(false);
    }
}

public class AccessRelationRowEntityTypeConfiguration : IEntityTypeConfiguration<AccessRelationRow>
{
    public void Configure(EntityTypeBuilder<AccessRelationRow> builder)
    {
        builder.ToTable("AccessRelations");

        builder.HasKey(r => new { r.ResourceName, r.Name });
        builder.Property(r => r.ResourceName).HasMaxLength(RelationTupleEntityTypeConfiguration.TypeLength).IsUnicode(false);
        builder.Property(r => r.Name).HasMaxLength(RelationTupleEntityTypeConfiguration.RelationLength).IsUnicode(false);
        builder.Property(r => r.AllowedSubjects).HasJsonConversion();
    }
}

public class AccessPermissionRowEntityTypeConfiguration : IEntityTypeConfiguration<AccessPermissionRow>
{
    private const int NameLength = 128;

    private static readonly JsonSerializerOptions ExpressionOptions = new(JsonColumnExtensions.DefaultOptions)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { AddExpressionTypes } }
    };

    public void Configure(EntityTypeBuilder<AccessPermissionRow> builder)
    {
        builder.ToTable("AccessPermissions");

        // a permission is defined on exactly one resource
        builder.HasKey(p => p.Name);
        builder.Property(p => p.Name).HasMaxLength(NameLength).IsUnicode(false);
        builder.Property(p => p.ResourceName).HasMaxLength(RelationTupleEntityTypeConfiguration.TypeLength).IsUnicode(false);
        builder.Property(p => p.Expression).HasJsonConversion(ExpressionOptions);
    }

    // the names are in the database, a rename needs a new seed
    private static void AddExpressionTypes(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Type != typeof(PermissionExpression))
            return;

        typeInfo.PolymorphismOptions = new JsonPolymorphismOptions
        {
            TypeDiscriminatorPropertyName = "kind",
            DerivedTypes =
            {
                new JsonDerivedType(typeof(RelationTerm), "relation"),
                new JsonDerivedType(typeof(PermissionTerm), "permission"),
                new JsonDerivedType(typeof(ThroughRelationTerm), "throughRelation"),
                new JsonDerivedType(typeof(ThroughPermissionTerm), "throughPermission"),
                new JsonDerivedType(typeof(SelfTerm), "self"),
                new JsonDerivedType(typeof(Union), "union"),
                new JsonDerivedType(typeof(Intersection), "intersection"),
                new JsonDerivedType(typeof(Exclusion), "exclusion")
            }
        };
    }
}

public class AccessSchemaStateRowEntityTypeConfiguration : IEntityTypeConfiguration<AccessSchemaStateRow>
{
    // sha-256 as hex
    private const int FingerprintLength = 64;

    public void Configure(EntityTypeBuilder<AccessSchemaStateRow> builder)
    {
        builder.ToTable("AccessSchemaState");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Fingerprint).HasMaxLength(FingerprintLength).IsUnicode(false);
    }
}
