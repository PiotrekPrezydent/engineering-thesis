using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.Access;

// may the caller do this on that object; default deny. Walks the rule of the permission like SpiceDB does. The
// caller is the id of a client and has no type: a projection of the client in a module (a member, a subscriber) has the
// same id, and the relation says which types its subjects have. One evaluator remembers the tuples it read and the
// answers for its last caller; a cycle in the tuples ends as denied and so does a walk deeper than MaxDepth
public sealed class AccessEvaluator
{
    public const int MaxDepth = 16;

    private readonly RelationGraph _graph;
    private readonly IRelationTupleReader _tuples;

    private readonly Dictionary<(ObjectKey Object, string Relation), IReadOnlyList<SubjectReference>> _subjects = [];

    // the value is the way that allows it
    private readonly Dictionary<Question, string?> _done = [];
    private readonly HashSet<Question> _running = [];
    private Guid _callerId;
    private int _cuts;

    public AccessEvaluator(RelationGraph graph, IRelationTupleReader tuples)
    {
        _graph = graph;
        _tuples = tuples;
    }

    public async Task<AccessDecision> CheckAsync(Guid callerId, string resourceType, string permission, Guid objectId,
        CancellationToken cancellationToken = default)
    {
        if (_callerId != callerId)
        {
            _done.Clear();
            _callerId = callerId;
        }

        var via = await PermissionAsync(permission, new ObjectKey(resourceType, objectId), 0, cancellationToken);
        return via is null ? AccessDecision.Denied : AccessDecision.AllowedVia(via);
    }

    // those of the objects on which the caller has the permission; the tuples of all the objects are read together, so
    // the number of queries depends on the graph and not on the number of objects
    public async Task<IReadOnlyList<Guid>> FilterAsync(Guid callerId, string resourceType, string permission, IReadOnlyCollection<Guid> objectIds,
        CancellationToken cancellationToken = default)
    {
        if (_graph.FindPermission(resourceType, permission) is not { } rule)
            return [];

        await ReadAheadAsync(resourceType, rule, objectIds, 0, cancellationToken);

        var allowed = new List<Guid>();
        foreach (var objectId in objectIds)
        {
            if ((await CheckAsync(callerId, resourceType, permission, objectId, cancellationToken)).Allowed)
                allowed.Add(objectId);
        }

        return allowed;
    }

    // whether the caller gives and takes back the relation of the object, without a relation: any of its relations; an
    // object the caller may not even read looks like a missing one
    public async Task<bool> ManagesAccessAsync(Guid callerId, string resourceType, Guid objectId, string? relation = null,
        CancellationToken cancellationToken = default)
    {
        var grantPermissions = relation is null
            ? _graph.GetGrantPermissions(resourceType)
            : new[] { _graph.FindGrantPermission(resourceType, relation) }.OfType<string>();

        foreach (var permission in grantPermissions)
        {
            if ((await CheckAsync(callerId, resourceType, permission, objectId, cancellationToken)).Allowed)
                return true;
        }

        if (_graph.FindReadPermission(resourceType) is { } read
            && (await CheckAsync(callerId, resourceType, read, objectId, cancellationToken)).Allowed)
            return false;

        throw new EntityNotFoundException(resourceType, objectId);
    }

    private Task<string?> PermissionAsync(string permission, ObjectKey obj, int depth, CancellationToken cancellationToken)
    {
        // a permission the resource does not have gives nothing
        if (_graph.FindPermission(obj.Type, permission) is not { } rule)
            return Task.FromResult<string?>(null);

        return OnceAsync(new Question(obj, permission, IsPermission: true), depth, () => RuleAsync(rule, obj, depth, cancellationToken));
    }

    private Task<string?> RelationAsync(string relation, ObjectKey obj, int depth, CancellationToken cancellationToken)
    {
        return OnceAsync(new Question(obj, relation, IsPermission: false), depth, async () =>
        {
            var subjects = await SubjectsAsync(obj, relation, cancellationToken);
            if (subjects.FirstOrDefault(s => s.Relation is null && s.Id == _callerId) is { } caller)
                return $"{obj}#{relation}@{caller}";

            foreach (var set in subjects.Where(s => s.Relation is not null))
            {
                if (await RelationAsync(set.Relation!, ObjectKey.Of(set), depth + 1, cancellationToken) is { } way)
                    return $"{obj}#{relation}@{set} > {way}";
            }

            return null;
        });
    }

    // a cycle or the depth limit cuts the walk; a denial reached through a cut is not remembered, the same question may
    // be allowed from another place
    private async Task<string?> OnceAsync(Question question, int depth, Func<Task<string?>> findWay)
    {
        if (_done.TryGetValue(question, out var known))
            return known;

        if (depth > MaxDepth || !_running.Add(question))
        {
            _cuts++;
            return null;
        }

        try
        {
            var cuts = _cuts;
            var via = await findWay();
            if (via is not null || cuts == _cuts)
                _done[question] = via;
            return via;
        }
        finally
        {
            _running.Remove(question);
        }
    }

    // the way that allows the rule on the object, or null
    private async Task<string?> RuleAsync(CompiledRule rule, ObjectKey obj, int depth, CancellationToken cancellationToken)
    {
        switch (rule)
        {
            case CompiledRule.Self:
                return obj.Id == _callerId ? $"{obj}" : null;

            case CompiledRule.DirectRelation direct:
                return await RelationAsync(direct.Relation, obj, depth, cancellationToken);

            case CompiledRule.ComputedUserset computed:
                return await PermissionAsync(computed.Permission, obj, depth, cancellationToken);

            case CompiledRule.TupleToUserset traverse:
                return await TraverseAsync(traverse, obj, depth, cancellationToken);

            case CompiledRule.Union union:
                foreach (var child in union.Children)
                {
                    if (await RuleAsync(child, obj, depth, cancellationToken) is { } way)
                        return way;
                }

                return null;

            case CompiledRule.Intersection intersection:
                var ways = new List<string>();
                foreach (var child in intersection.Children)
                {
                    if (await RuleAsync(child, obj, depth, cancellationToken) is not { } way)
                        return null;
                    ways.Add(way);
                }

                return string.Join(" & ", ways);

            case CompiledRule.Exclusion exclusion:
                if (await RuleAsync(exclusion.Base, obj, depth, cancellationToken) is not { } baseWay)
                    return null;

                // a cut walk does not know whether the caller is excluded, and not knowing must not allow
                var cuts = _cuts;
                var excluded = await RuleAsync(exclusion.Subtract, obj, depth, cancellationToken);
                return excluded is null && cuts == _cuts ? baseWay : null;

            default:
                throw new InvalidOperationException($"Unknown rule {rule.GetType().Name}");
        }
    }

    private async Task<string?> TraverseAsync(CompiledRule.TupleToUserset rule, ObjectKey obj, int depth, CancellationToken cancellationToken)
    {
        foreach (var subject in await SubjectsAsync(obj, rule.TupleRelation, cancellationToken))
        {
            var parent = ObjectKey.Of(subject);
            var way = rule.IsPermission
                ? await PermissionAsync(rule.TargetName, parent, depth + 1, cancellationToken)
                : await RelationAsync(rule.TargetName, parent, depth + 1, cancellationToken);
            if (way is not null)
                return $"{obj}#{rule.TupleRelation}@{subject} > {way}";
        }

        return null;
    }

    private async Task<IReadOnlyList<SubjectReference>> SubjectsAsync(ObjectKey obj, string relation, CancellationToken cancellationToken)
    {
        await ReadSubjectsAsync(obj.Type, relation, [obj.Id], cancellationToken);
        return _subjects[(obj, relation)];
    }

    // one query for the objects whose subjects are not known yet; a tuple the graph does not allow any more gives nothing
    private async Task ReadSubjectsAsync(string resourceType, string relation, IReadOnlyCollection<Guid> objectIds, CancellationToken cancellationToken)
    {
        var missing = objectIds.Where(id => !_subjects.ContainsKey((new ObjectKey(resourceType, id), relation))).Distinct().ToList();
        if (missing.Count == 0)
            return;

        var subjects = await _tuples.GetSubjectsAsync(resourceType, relation, missing, cancellationToken);
        foreach (var id in missing)
            _subjects[(new ObjectKey(resourceType, id), relation)] = subjects[id]
                .Where(s => _graph.IsRelationAllowed(resourceType, relation, s.Type, s.Relation))
                .ToList();
    }

    // reads every tuple the rule may ask about for all the objects, level by level; the members of a subject set
    // are read later, when a check comes to them
    private async Task ReadAheadAsync(string resourceType, CompiledRule rule, IReadOnlyCollection<Guid> objectIds, int depth,
        CancellationToken cancellationToken)
    {
        if (objectIds.Count == 0 || depth > MaxDepth)
            return;

        switch (rule)
        {
            case CompiledRule.DirectRelation direct:
                await ReadSubjectsAsync(resourceType, direct.Relation, objectIds, cancellationToken);
                break;

            case CompiledRule.ComputedUserset computed when _graph.FindPermission(resourceType, computed.Permission) is { } permissionRule:
                await ReadAheadAsync(resourceType, permissionRule, objectIds, depth + 1, cancellationToken);
                break;

            case CompiledRule.TupleToUserset traverse:
                foreach (var parents in await ReadParentsAsync(resourceType, traverse.TupleRelation, objectIds, cancellationToken))
                {
                    if (!traverse.IsPermission)
                        await ReadSubjectsAsync(parents.Key, traverse.TargetName, parents.ToList(), cancellationToken);
                    else if (_graph.FindPermission(parents.Key, traverse.TargetName) is { } parentRule)
                        await ReadAheadAsync(parents.Key, parentRule, parents.ToList(), depth + 1, cancellationToken);
                }

                break;

            case CompiledRule.Union union:
                foreach (var child in union.Children)
                    await ReadAheadAsync(resourceType, child, objectIds, depth, cancellationToken);
                break;

            case CompiledRule.Intersection intersection:
                foreach (var child in intersection.Children)
                    await ReadAheadAsync(resourceType, child, objectIds, depth, cancellationToken);
                break;

            case CompiledRule.Exclusion exclusion:
                await ReadAheadAsync(resourceType, exclusion.Base, objectIds, depth, cancellationToken);
                await ReadAheadAsync(resourceType, exclusion.Subtract, objectIds, depth, cancellationToken);
                break;
        }
    }

    private async Task<IEnumerable<IGrouping<string, Guid>>> ReadParentsAsync(string resourceType, string relation, IReadOnlyCollection<Guid> objectIds,
        CancellationToken cancellationToken)
    {
        await ReadSubjectsAsync(resourceType, relation, objectIds, cancellationToken);
        return objectIds.SelectMany(id => _subjects[(new ObjectKey(resourceType, id), relation)])
            .Select(ObjectKey.Of)
            .Distinct()
            .GroupBy(parent => parent.Type, parent => parent.Id)
            .ToList();
    }

    private readonly record struct ObjectKey(string Type, Guid Id)
    {
        // for a subject set (group:{id}#member) the object of the set
        public static ObjectKey Of(SubjectReference subject) => new(subject.Type, subject.Id);

        public override string ToString() => $"{Type}:{Id}";
    }

    // a permission and a relation of one object may have the same name
    private readonly record struct Question(ObjectKey Object, string Name, bool IsPermission);
}
