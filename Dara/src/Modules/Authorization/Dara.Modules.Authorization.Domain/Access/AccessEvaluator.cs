namespace Dara.Modules.Authorization.Domain.Access;

// may the caller (a client) do this on that object; default deny. Like a check of SpiceDB: a permission is allowed when
// one of its terms is: self when the object is the caller; a relation when one of its tuples names a client the caller
// stands for; an arrow relation->permission when the caller holds that permission on a subject of the relation,
// checked the same way, recursively. A caller stands for a client when it is that client or holds the act-as
// permission of the schema on it (identity.client:act_as: the panel acts for every client of its account), so no
// other module needs to know about the panel. One evaluator serves the checks of one caller: every (permission,
// object) is evaluated once, a cycle in the tuples ends as denied and the recursion stops at MaxDepth
public sealed class AccessEvaluator
{
    public const int MaxDepth = 16;

    private readonly AccessSchema _schema;
    private readonly IRelationGraph _graph;
    private readonly Dictionary<string, string?> _done = new(StringComparer.Ordinal);
    private readonly HashSet<string> _running = new(StringComparer.Ordinal);
    private string _callerId = "";
    private int _cuts;

    public AccessEvaluator(AccessSchema schema, IRelationGraph graph)
    {
        _schema = schema;
        _graph = graph;
    }

    public async Task<AccessDecision> CheckAsync(string callerId, string permissionCode, string objectId, CancellationToken cancellationToken = default)
    {
        if (_callerId != callerId)
        {
            _done.Clear();
            _callerId = callerId;
        }

        var via = await PermissionAsync(permissionCode, objectId, 0, cancellationToken);
        return via is null ? AccessDecision.Denied : AccessDecision.AllowedVia(via);
    }

    // the way that allows the permission on the object, or null
    private async Task<string?> PermissionAsync(string permissionCode, string objectId, int depth, CancellationToken cancellationToken)
    {
        var key = $"{permissionCode}@{objectId}";
        if (_done.TryGetValue(key, out var known))
            return known;

        if (_schema.FindPermission(permissionCode) is not { } permission)
            return null;

        // a cycle or the depth limit cuts the walk; a denial reached through a cut is not remembered, the same question
        // may be allowed from another place
        if (depth > MaxDepth || !_running.Add(key))
        {
            _cuts++;
            return null;
        }

        var cuts = _cuts;
        string? via = null;
        foreach (var term in permission.Terms)
        {
            via = await TermAsync(permission, term, objectId, depth, cancellationToken);
            if (via is not null)
                break;
        }

        _running.Remove(key);
        if (via is not null || cuts == _cuts)
            _done[key] = via;
        return via;
    }

    private async Task<string?> TermAsync(SchemaPermission permission, SchemaTerm term, string objectId, int depth, CancellationToken cancellationToken)
    {
        var type = permission.ResourceType;
        if (term.IsSelf)
            return type == _schema.CallerType && objectId == _callerId ? $"{type}:{objectId} is the caller" : null;

        if (_schema.FindRelation(type, term.Relation!) is not { } relation)
            return null;

        var subjects = await _graph.GetSubjectIdsAsync(type, objectId, relation.Name, relation.SubjectType, cancellationToken);
        var tuple = $"{type}:{objectId}#{relation.Name}";
        if (term.IsArrow)
        {
            foreach (var subject in subjects)
            {
                if (await PermissionAsync(term.SubjectPermission!, subject, depth + 1, cancellationToken) is { } way)
                    return $"{tuple}@{relation.SubjectType}:{subject} > {way}";
            }

            return null;
        }

        if (subjects.Contains(_callerId))
            return $"{tuple}@{relation.SubjectType}:{_callerId}";

        foreach (var subject in subjects)
        {
            if (await PermissionAsync(_schema.ActAsPermission, subject, depth + 1, cancellationToken) is { } way)
                return $"{tuple}@{relation.SubjectType}:{subject} > {_schema.ActAsPermission}: {way}";
        }

        return null;
    }
}
