using Dara.DevTools.Parts;

namespace Dara.DevTools.Runtime;

// the order of a start: the chosen parts (with their dependencies, or only the dependencies among them), each after the
// parts it depends on; a cycle is an error. Parts that hold the databases (HoldsDatabase) stop before the migrations
// and start after them: the migration of ReadCommittedSnapshot needs a database without other connections
public static class DependencyPlan
{
    public static IReadOnlyList<IPart> Order(IEnumerable<IPart> chosen, Func<string, IPart> resolve, bool withDependencies = true)
    {
        var chosenList = chosen.ToList();
        var chosenNames = chosenList.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ordered = new List<IPart>();
        var visited = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        void Visit(IPart part)
        {
            if (visited.TryGetValue(part.Name, out var done))
            {
                if (!done)
                    throw new InvalidOperationException($"the dependencies of {part.Name} form a cycle");
                return;
            }

            visited[part.Name] = false;
            foreach (var dependency in part.DependsOn)
            {
                if (withDependencies || chosenNames.Contains(dependency))
                    Visit(resolve(dependency));
            }

            visited[part.Name] = true;
            ordered.Add(part);
        }

        foreach (var part in chosenList)
            Visit(part);

        return ordered;
    }

    // the order of a stop: the parts that depend on others first
    public static IReadOnlyList<string> StopOrder(IEnumerable<string> names, IReadOnlyList<IPart> catalog, Func<string, IPart> resolve)
    {
        var rank = Order(catalog, resolve).Select((p, i) => (p.Name, i)).ToDictionary(x => x.Name, x => x.i, StringComparer.OrdinalIgnoreCase);
        // clients and parts outside the catalog go first
        return names.OrderByDescending(n => rank.TryGetValue(n, out var r) ? r : int.MaxValue).ToList();
    }

    public static bool IsMigrations(IPart part)
    {
        return part.Name.Equals(PartCatalog.Migrations, StringComparison.OrdinalIgnoreCase);
    }
}
