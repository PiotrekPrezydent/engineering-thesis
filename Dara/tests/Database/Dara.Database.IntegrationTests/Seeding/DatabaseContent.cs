using System.Text.RegularExpressions;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Group = Dara.Modules.Groups.Domain.Groups.Group;

namespace Dara.Database.IntegrationTests.Seeding;

// everything the modules keep, except their queues, as sorted lines of text: two databases with the same accounts, clients and
// groups give the same lines. An id is replaced with the name of its object and a time with a word. A new entity or column is
// in the lines without any change here
public static partial class DatabaseContent
{
    // random or a count of the saves, so only its presence is compared
    private static readonly HashSet<string> RandomValues =
        ["User.PasswordHash", "RefreshToken.TokenHash", "ApiKey.EncryptedKey", "AgentOwner.Revision", "UserSession.Revision", "JoinCode.Value"];

    // the number of the event that made a row; the seed has no events and writes 0, older than every event
    private const string EventNumber = "SourceSequence";

    public static async Task<IReadOnlyList<string>> ReadAsync(IReadOnlyList<DbContext> contexts, CancellationToken cancellationToken)
    {
        var entries = new List<EntityEntry>();
        foreach (var context in contexts)
        {
            foreach (var entity in context.Model.GetEntityTypes().Where(e => !e.IsOwned() && !IsQueue(e)))
                await LoadAsync(context, entity.ClrType, cancellationToken);
            entries.AddRange(context.ChangeTracker.Entries());
        }

        var names = NamesOf(entries.Select(e => e.Entity));
        return entries.Select(e => Describe(e, names)).Order(StringComparer.Ordinal).ToList();
    }

    private static bool IsQueue(IEntityType entity) =>
        entity.ClrType.IsAssignableTo(typeof(EventMessage)) || entity.ClrType == typeof(InternalCommand);

    private static Task LoadAsync(DbContext context, Type entity, CancellationToken cancellationToken)
    {
        var set = (IQueryable<object>)typeof(DbContext).GetMethod(nameof(DbContext.Set), [])!.MakeGenericMethod(entity).Invoke(context, null)!;
        return set.LoadAsync(cancellationToken);
    }

    private static Dictionary<Guid, string> NamesOf(IEnumerable<object> entities)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var entity in entities)
        {
            (Guid Id, string Name)? named = entity switch
            {
                User user => (user.Id.Value, $"user {user.Login}"),
                Client client => (client.Id.Value, $"client {client.Name}"),
                Group group => (group.Id.Value, $"group {group.Name}"),
                ApiKey key => (key.Id.Value, $"key {key.Name}"),
                AgentConfiguration agent => (agent.Id.Value, $"agent {agent.Name}"),
                FileStorageServer server => (server.Id.Value, $"server {server.Name}"),
                _ => null
            };
            if (named is { } found)
                names.Add(found.Id, found.Name);
        }

        return names;
    }

    [GeneratedRegex("[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}")]
    private static partial Regex IdPattern();

    private static string Describe(EntityEntry entry, IReadOnlyDictionary<Guid, string> names)
    {
        var values = entry.Properties
            .Where(p => p.Metadata.Name != EventNumber)
            .OrderBy(p => p.Metadata.Name, StringComparer.Ordinal)
            .Select(p => $"{p.Metadata.Name}={Describe(p, names)}");
        return $"{entry.Metadata.ShortName()}: {string.Join(", ", values)}";
    }

    private static string Describe(PropertyEntry property, IReadOnlyDictionary<Guid, string> names)
    {
        var converter = property.Metadata.GetTypeMapping().Converter;
        var value = property.CurrentValue is { } current && converter is not null ? converter.ConvertToProvider(current) : property.CurrentValue;
        if (value is null)
            return "none";
        if (RandomValues.Contains($"{property.EntityEntry.Metadata.ShortName()}.{property.Metadata.Name}"))
            return "some";
        if (value is DateTime)
            return "a time";
        // also the ids inside a list kept as json
        return IdPattern().Replace(value.ToString()!, id => names.GetValueOrDefault(Guid.Parse(id.Value), "an id"));
    }
}
