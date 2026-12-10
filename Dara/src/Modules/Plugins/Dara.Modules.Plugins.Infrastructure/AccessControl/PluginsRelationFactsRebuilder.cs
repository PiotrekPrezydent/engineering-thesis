using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Infrastructure.AccessControl;

// the same facts as ConfigureRelationFacts of PluginsCompositionRoot gives for what was not removed; readers are granted by
// hand, so they are not here
public class PluginsRelationFactsRebuilder : IRelationFactsRebuilder
{
    private readonly PluginsContext _context;

    public PluginsRelationFactsRebuilder(PluginsContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<RelationFact>> GetCurrentFactsAsync()
    {
        var servers = await _context.FileStorageServers
            .Where(s => !s.IsRemoved)
            .Select(s => new { s.Id, s.OwnerId })
            .ToListAsync();
        var plugins = await _context.Plugins
            .Where(p => !p.IsRemoved)
            .Select(p => new { p.Id, p.ServerId, p.OwnerId })
            .ToListAsync();
        var installations = await _context.PluginInstallations
            .Select(i => new { i.Id, i.SubscriberId })
            .ToListAsync();

        var facts = new List<RelationFact>();
        foreach (var row in servers)
        {
            facts.Add(RelationFact.Add(PluginsResources.StorageServer.Ref(row.Id), PluginsRelations.Owner, IdentityNames.User.Ref(row.OwnerId)));
        }

        foreach (var row in plugins)
        {
            var plugin = PluginsResources.Plugin.Ref(row.Id);
            facts.Add(RelationFact.Add(plugin, PluginsRelations.Owner, IdentityNames.User.Ref(row.OwnerId)));
            facts.Add(RelationFact.Add(plugin, PluginsRelations.Parent, PluginsResources.StorageServer.Ref(row.ServerId)));
        }

        foreach (var row in installations)
        {
            facts.Add(RelationFact.Add(
                PluginsResources.PluginInstallation.Ref(row.Id), PluginsRelations.Subscriber, PluginsResources.Subscriber.Ref(row.SubscriberId)));
        }

        return facts;
    }
}
