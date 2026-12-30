namespace Dara.Clients.Web.Session;

// the names of the ids in the address (a client, a group, a plugin...), so the crumbs of the top bar show a name
// instead of a short id; a page tells the name of its own id after it reads it, an id without a name keeps the short id
public sealed class CrumbNames
{
    private readonly Dictionary<Guid, string> names = [];

    public event Action? Changed;

    public string? Of(Guid id) => names.GetValueOrDefault(id);

    public void Set(Guid id, string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || names.TryGetValue(id, out var known) && known == name)
            return;

        names[id] = name;
        Changed?.Invoke();
    }

    // the next account must not see the names of this one
    public void Clear() => names.Clear();
}
