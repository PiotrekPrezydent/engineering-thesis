using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.Access.Schema;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.Persistence.Schema;

public class AccessSchemaRepository : IAccessSchemaRepository
{
    private readonly AuthorizationContext _context;

    public AccessSchemaRepository(AuthorizationContext context)
    {
        _context = context;
    }

    public async Task<string?> FindFingerprintAsync(CancellationToken cancellationToken = default)
    {
        return await _context.AccessSchemaState.AsNoTracking().Select(s => s.Fingerprint).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<AccessSchema> GetAsync(CancellationToken cancellationToken = default)
    {
        var resources = await _context.AccessResources.AsNoTracking().OrderBy(r => r.Name).ToListAsync(cancellationToken);
        var relations = await _context.AccessRelations.AsNoTracking().OrderBy(r => r.Name).ToListAsync(cancellationToken);
        var permissions = await _context.AccessPermissions.AsNoTracking().OrderBy(p => p.Name).ToListAsync(cancellationToken);

        var relationsOf = relations.ToLookup(r => r.ResourceName, ToSchema);
        var permissionsOf = permissions.ToLookup(p => p.ResourceName, p => new PermissionSchema(new Permission(p.Name), p.Expression));
        return new AccessSchema(resources
            .Select(r => new ResourceSchema(new Resource(r.Name), relationsOf[r.Name].ToList(), permissionsOf[r.Name].ToList()))
            .ToList());
    }

    public async Task SaveAsync(AccessSchema schema, string fingerprint, CancellationToken cancellationToken = default)
    {
        // ef turns a removed and an added row of one key into an update
        _context.RemoveRange(await _context.AccessSchemaState.ToListAsync(cancellationToken));
        _context.RemoveRange(await _context.AccessPermissions.ToListAsync(cancellationToken));
        _context.RemoveRange(await _context.AccessRelations.ToListAsync(cancellationToken));
        _context.RemoveRange(await _context.AccessResources.ToListAsync(cancellationToken));

        foreach (var resource in schema.Resources)
        {
            var name = resource.Resource.Name;
            _context.Add(new AccessResourceRow { Name = name });
            _context.AddRange(resource.Relations.Select(r => new AccessRelationRow
            {
                ResourceName = name,
                Name = r.Relation.Name,
                AllowedSubjects = SubjectTypes.AllowedBy(r)
            }));
            _context.AddRange(resource.Permissions.Select(p => new AccessPermissionRow
            {
                Name = p.Permission.Name,
                ResourceName = name,
                Expression = p.Expression
            }));
        }

        _context.Add(new AccessSchemaStateRow { Fingerprint = fingerprint });
        await _context.SaveChangesAsync(cancellationToken);
    }

    private static RelationSchema ToSchema(AccessRelationRow row)
    {
        var subjects = row.AllowedSubjects.Select(SubjectTypes.Parse).ToList();
        return new RelationSchema(new Relation(row.Name),
            subjects.Where(s => s.Relation is null).Select(s => s.Resource).ToList(),
            subjects.Where(s => s.Relation is not null).Select(s => new SubjectSet(s.Resource, s.Relation!)).ToList());
    }
}
