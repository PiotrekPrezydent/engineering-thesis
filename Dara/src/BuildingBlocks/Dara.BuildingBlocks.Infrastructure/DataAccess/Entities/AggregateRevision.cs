using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;

// RowVersion changes only when the row of the root is written, so a change of a child with a table of its own would not
// conflict with another save of the same aggregate; a root that has this column is written with every change of its children
public static class AggregateRevision
{
    private const string PropertyName = "Revision";

    // for a root with a RowVersion and children in tables of their own, the domain does not know the column
    public static EntityTypeBuilder<TRoot> HasRevisionOfChildren<TRoot>(this EntityTypeBuilder<TRoot> builder) where TRoot : class
    {
        builder.Property<int>(PropertyName);
        return builder;
    }

    // called right before the save, after the last change of the domain
    internal static void RaiseForChangedChildren(DbContext context)
    {
        // finds the changes too
        var entries = context.ChangeTracker.Entries().ToList();
        if (!entries.Any(IsRootWithRevision))
            return;

        foreach (var entry in entries.Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            // a changed root is written anyway, and a new or a removed one has nothing to conflict with
            if (IsRootWithRevision(entry) || RootOf(entry, entries) is not { State: EntityState.Unchanged or EntityState.Modified } root)
                continue;

            // from the value read, so many changed children raise it once
            var revision = root.Property(PropertyName);
            revision.CurrentValue = (int)revision.OriginalValue! + 1;
        }
    }

    private static bool IsRootWithRevision(EntityEntry entry) => entry.Metadata.FindProperty(PropertyName) is not null;

    private static EntityEntry? RootOf(EntityEntry entry, IReadOnlyList<EntityEntry> entries)
    {
        for (var parent = ParentOf(entry, entries); parent is not null; parent = ParentOf(parent, entries))
        {
            if (IsRootWithRevision(parent))
                return parent;
        }

        return null;
    }

    // the entity that has this one in a property; a foreign key without such a property points to another aggregate
    private static EntityEntry? ParentOf(EntityEntry entry, IReadOnlyList<EntityEntry> entries)
    {
        return entry.Metadata.GetForeignKeys()
            .Where(key => key.PrincipalToDependent is not null)
            .Select(key => entries.FirstOrDefault(parent => IsPrincipal(parent, key, entry)))
            .FirstOrDefault(parent => parent is not null);
    }

    private static bool IsPrincipal(EntityEntry parent, IForeignKey key, EntityEntry child)
    {
        return key.PrincipalEntityType.IsAssignableFrom(parent.Metadata)
               && key.Properties.Zip(key.PrincipalKey.Properties)
                   .All(pair => Equals(KeyValue(child, pair.First), parent.Property(pair.Second).CurrentValue));
    }

    // a child taken out of its parent keeps only the original value
    private static object? KeyValue(EntityEntry child, IProperty property)
    {
        var value = child.Property(property);
        return child.State == EntityState.Added ? value.CurrentValue : value.OriginalValue;
    }
}
