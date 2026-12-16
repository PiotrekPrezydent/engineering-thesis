using Dara.DevTools.Clients;
using Dara.DevTools.Parts;

namespace Dara.DevTools.Stacks;

// the built-in stacks; no file of own stacks: a list of parts in the command does the same
public static class StackCatalog
{
    private static readonly string[] Infra = [PartCatalog.SqlServer, PartCatalog.Migrations];
    private static readonly string[] Backend = [.. Infra, PartCatalog.StorageApi, PartCatalog.WebPanel, PartCatalog.Api];

    public static IReadOnlyList<Stack> All { get; } =
    [
        new("infra", Infra, "SQL Server in Docker and the migrations with the seed data", SeedAccounts.SeedName),
        new("backend", Backend, "infra, the file storage server and the api with the panel", SeedAccounts.SeedName),
        new("all", [.. Backend, PartCatalog.ClientCli], "backend and a console client of bob", SeedAccounts.SeedName),
        new("agent-tests", [PartCatalog.AgentTests], "the explicit agent run scenarios against real model providers")
    ];

    public static Stack? Find(string name)
    {
        return All.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }
}
