using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.Access.Schema;

namespace Dara.Modules.Authorization.Application.Access;

// may the caller do this on that object; default deny. Walks the expression of the permission like SpiceDB does. The
// caller is the id of a client and has no type: a projection of the client in a module (a member, a subscriber) has the
// same id, and the relation says which types its subjects have. One evaluator remembers the tuples it read and the
// answers for its last caller; a cycle in the tuples ends as denied and so does a walk deeper than MaxDepth
public sealed class AccessEvaluator
{
    public const int MaxDepth = 16;

    private readonly AccessSchemaStore _schema;
    private readonly IRelationGraph _graph;

    private readonly Dictionary<(ResourceRef Object, Relation Relation), IReadOnlyList<RelationSubject>> _subjects = [];

    // the key is a permission or a relation of an object, the value is the way that allows it
    private readonly Dictionary<(object Asked, ResourceRef Object), string?> _done = [];
    private readonly HashSet<(object Asked, ResourceRef Object)> _running = [];
    private Guid _callerId;
    private int _cuts;

    public AccessEvaluator(AccessSchemaStore schema, IRelationGraph graph)
    {
        _schema = schema;
        _graph = graph;
    }

    public async Task<AccessDecision> CheckAsync(Guid callerId, Permission permission, Guid objectId, CancellationToken cancellationToken = default)
    {
        if (_callerId != callerId)
        {
            _done.Clear();
            _callerId = callerId;
        }

        if (_schema.FindPermission(permission) is not { } declared)
            return AccessDecision.Denied;

        var via = await PermissionAsync(permission, declared.Resource.Ref(objectId), 0, cancellationToken);
        return via is null ? AccessDecision.Denied : AccessDecision.AllowedVia(via);
    }

    // those of the objects on which the caller has the permission; the tuples of all the objects are read together, so
    // the number of queries depends on the schema and not on the number of objects
    public async Task<IReadOnlyList<Guid>> FilterAsync(Guid callerId, Permission permission, IReadOnlyCollection<Guid> objectIds,
        CancellationToken cancellationToken = default)
    {
        if (_schema.FindPermission(permission) is not { } declared)
            return [];

        await ReadAheadAsync(declared.Resource, declared.Expression, objectIds, 0, cancellationToken);

        var allowed = new List<Guid>();
        foreach (var objectId in objectIds)
        {
            if ((await CheckAsync(callerId, permission, objectId, cancellationToken)).Allowed)
                allowed.Add(objectId);
        }

        return allowed;
    }

    // whether the caller gives and takes back the relation of the object, without a relation: any of its relations; an
    // object the caller may not even read looks like a missing one
    public async Task<bool> ManagesAccessAsync(Guid callerId, ResourceRef obj, Relation? relation = null, CancellationToken cancellationToken = default)
    {
        var resource = obj.Resource.Name;
        var grantPermissions = relation is null
            ? _schema.GetGrantPermissions(resource)
            : new[] { _schema.FindGrantPermission(resource, relation.Name) }.OfType<Permission>();

        foreach (var permission in grantPermissions)
        {
            if ((await CheckAsync(callerId, permission, obj.Id, cancellationToken)).Allowed)
                return true;
        }

        if (_schema.FindReadPermission(resource) is { } read && (await CheckAsync(callerId, read, obj.Id, cancellationToken)).Allowed)
            return false;

        throw new EntityNotFoundException(resource, obj.Id);
    }

    private Task<string?> PermissionAsync(Permission permission, ResourceRef obj, int depth, CancellationToken cancellationToken)
    {
        // a parent of another resource than the permission is defined on has nothing to give
        if (_schema.FindPermission(permission) is not { } declared || declared.Resource != obj.Resource)
            return Task.FromResult<string?>(null);

        return OnceAsync(permission, obj, depth, () => ExpressionAsync(declared.Expression, obj, depth, cancellationToken));
    }

    private Task<string?> RelationAsync(Relation relation, ResourceRef obj, int depth, CancellationToken cancellationToken)
    {
        return OnceAsync(relation, obj, depth, async () =>
        {
            var subjects = await SubjectsAsync(obj, relation, cancellationToken);
            if (subjects.FirstOrDefault(s => s.Relation is null && s.Object.Id == _callerId) is { } caller)
                return $"{obj}#{relation.Name}@{caller}";

            foreach (var set in subjects.Where(s => s.Relation is not null))
            {
                if (await RelationAsync(set.Relation!, set.Object, depth + 1, cancellationToken) is { } way)
                    return $"{obj}#{relation.Name}@{set} > {way}";
            }

            return null;
        });
    }

    // a cycle or the depth limit cuts the walk; a denial reached through a cut is not remembered, the same question may
    // be allowed from another place
    private async Task<string?> OnceAsync(object asked, ResourceRef obj, int depth, Func<Task<string?>> findWay)
    {
        var key = (asked, obj);
        if (_done.TryGetValue(key, out var known))
            return known;

        if (depth > MaxDepth || !_running.Add(key))
        {
            _cuts++;
            return null;
        }

        try
        {
            var cuts = _cuts;
            var via = await findWay();
            if (via is not null || cuts == _cuts)
                _done[key] = via;
            return via;
        }
        finally
        {
            _running.Remove(key);
        }
    }

    // the way that allows the expression on the object, or null
    private async Task<string?> ExpressionAsync(PermissionExpression expression, ResourceRef obj, int depth, CancellationToken cancellationToken)
    {
        switch (expression)
        {
            case RelationTerm term:
                return await RelationAsync(term.Relation, obj, depth, cancellationToken);

            case PermissionTerm term:
                return await PermissionAsync(term.Permission, obj, depth, cancellationToken);

            case ThroughRelationTerm term:
                return await ThroughAsync(obj, term.Via, parent => RelationAsync(term.Relation, parent, depth + 1, cancellationToken), cancellationToken);

            case ThroughPermissionTerm term:
                return await ThroughAsync(obj, term.Via, parent => PermissionAsync(term.Permission, parent, depth + 1, cancellationToken), cancellationToken);

            case SelfTerm:
                return obj.Id == _callerId ? $"{obj} is the caller" : null;

            case Union union:
                foreach (var operand in union.Operands)
                {
                    if (await ExpressionAsync(operand, obj, depth, cancellationToken) is { } way)
                        return way;
                }

                return null;

            case Intersection intersection:
                var ways = new List<string>();
                foreach (var operand in intersection.Operands)
                {
                    if (await ExpressionAsync(operand, obj, depth, cancellationToken) is not { } way)
                        return null;
                    ways.Add(way);
                }

                return string.Join(" & ", ways);

            case Exclusion exclusion:
                if (await ExpressionAsync(exclusion.Base, obj, depth, cancellationToken) is not { } baseWay)
                    return null;

                // a cut walk does not know whether the caller is excluded, and not knowing must not allow
                var cuts = _cuts;
                var excluded = await ExpressionAsync(exclusion.Excluded, obj, depth, cancellationToken);
                return excluded is null && cuts == _cuts ? baseWay : null;

            default:
                throw new InvalidOperationException($"Unknown permission expression {expression.GetType().Name}");
        }
    }

    private async Task<string?> ThroughAsync(ResourceRef obj, Relation via, Func<ResourceRef, Task<string?>> findWay, CancellationToken cancellationToken)
    {
        foreach (var parent in await SubjectsAsync(obj, via, cancellationToken))
        {
            if (await findWay(parent.Object) is { } way)
                return $"{obj}#{via.Name}@{parent} > {way}";
        }

        return null;
    }

    private async Task<IReadOnlyList<RelationSubject>> SubjectsAsync(ResourceRef obj, Relation relation, CancellationToken cancellationToken)
    {
        await ReadSubjectsAsync(obj.Resource, relation, [obj.Id], cancellationToken);
        return _subjects[(obj, relation)];
    }

    // one query for the objects whose subjects are not known yet; a tuple the schema does not allow any more gives nothing
    private async Task ReadSubjectsAsync(Resource resource, Relation relation, IReadOnlyCollection<Guid> objectIds, CancellationToken cancellationToken)
    {
        var missing = objectIds.Where(id => !_subjects.ContainsKey((resource.Ref(id), relation))).Distinct().ToList();
        if (missing.Count == 0)
            return;

        var subjects = await _graph.GetSubjectsAsync(resource, relation, missing, cancellationToken);
        foreach (var id in missing)
            _subjects[(resource.Ref(id), relation)] = subjects[id]
                .Where(s => _schema.IsRelationDeclared(resource.Name, relation.Name, s.Type))
                .ToList();
    }

    // reads every tuple the expression may ask about for all the objects, level by level; the members of a subject set
    // are read later, when a check comes to them
    private async Task ReadAheadAsync(Resource resource, PermissionExpression expression, IReadOnlyCollection<Guid> objectIds, int depth,
        CancellationToken cancellationToken)
    {
        if (objectIds.Count == 0 || depth > MaxDepth)
            return;

        switch (expression)
        {
            case RelationTerm term:
                await ReadSubjectsAsync(resource, term.Relation, objectIds, cancellationToken);
                break;

            case PermissionTerm term when _schema.FindPermission(term.Permission) is { } declared:
                await ReadAheadAsync(resource, declared.Expression, objectIds, depth + 1, cancellationToken);
                break;

            case ThroughRelationTerm term:
                foreach (var parents in await ReadParentsAsync(resource, term.Via, objectIds, cancellationToken))
                    await ReadSubjectsAsync(parents.Key, term.Relation, parents.ToList(), cancellationToken);
                break;

            case ThroughPermissionTerm term when _schema.FindPermission(term.Permission) is { } declared:
                foreach (var parents in await ReadParentsAsync(resource, term.Via, objectIds, cancellationToken))
                {
                    if (parents.Key == declared.Resource)
                        await ReadAheadAsync(parents.Key, declared.Expression, parents.ToList(), depth + 1, cancellationToken);
                }

                break;

            case Union union:
                foreach (var operand in union.Operands)
                    await ReadAheadAsync(resource, operand, objectIds, depth, cancellationToken);
                break;

            case Intersection intersection:
                foreach (var operand in intersection.Operands)
                    await ReadAheadAsync(resource, operand, objectIds, depth, cancellationToken);
                break;

            case Exclusion exclusion:
                await ReadAheadAsync(resource, exclusion.Base, objectIds, depth, cancellationToken);
                await ReadAheadAsync(resource, exclusion.Excluded, objectIds, depth, cancellationToken);
                break;
        }
    }

    private async Task<IEnumerable<IGrouping<Resource, Guid>>> ReadParentsAsync(Resource resource, Relation via, IReadOnlyCollection<Guid> objectIds,
        CancellationToken cancellationToken)
    {
        await ReadSubjectsAsync(resource, via, objectIds, cancellationToken);
        return objectIds.SelectMany(id => _subjects[(resource.Ref(id), via)])
            .Select(s => s.Object)
            .Distinct()
            .GroupBy(parent => parent.Resource, parent => parent.Id)
            .ToList();
    }
}
