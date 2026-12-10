using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Identity.Infrastructure.AccessControl;

// the same facts as ConfigureRelationFacts of IdentityCompositionRoot gives for the clients that are not revoked; a
// manager is given by hand, so it has no entity to read it from
public class IdentityRelationFactsRebuilder : IRelationFactsRebuilder
{
    private readonly IdentityContext _context;

    public IdentityRelationFactsRebuilder(IdentityContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<RelationFact>> GetCurrentFactsAsync()
    {
        var clients = await _context.Clients
            .Where(c => c.RevokedAt == null)
            .Select(c => new { c.Id, c.UserId, c.IsMain })
            .ToListAsync();

        var facts = new List<RelationFact>();
        foreach (var row in clients)
        {
            var client = IdentityResources.Client.Ref(row.Id);
            var user = IdentityResources.User.Ref(row.UserId);

            facts.Add(RelationFact.Add(client, IdentityRelations.Account, user));
            if (row.IsMain)
            {
                facts.Add(RelationFact.Add(user, IdentityRelations.MainPanel, client));
                continue;
            }

            facts.Add(RelationFact.Add(user, IdentityRelations.AuthorizedClient, client));
            facts.Add(RelationFact.Add(client, IdentityRelations.ControlledBy, user));
        }

        return facts;
    }
}
