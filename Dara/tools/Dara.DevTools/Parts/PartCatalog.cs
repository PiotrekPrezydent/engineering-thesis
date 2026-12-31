using Dara.DevTools.Parts.AgentRunTests;
using Dara.DevTools.Parts.Api;
using Dara.DevTools.Parts.Clients;
using Dara.DevTools.Parts.Migrations;
using Dara.DevTools.Parts.SqlServer;
using Dara.DevTools.Parts.StorageApi;
using Dara.DevTools.Parts.WebPanel;

namespace Dara.DevTools.Parts;

// the parts by name and their dependencies; a console client is a part per instance, client-cli:dt-<name>, and the
// name client-cli alone is the client of up all
public sealed class PartCatalog
{
    public const string SqlServer = "sql-server";
    public const string Migrations = "migrations";
    public const string StorageApi = "storage-api";
    public const string WebPanel = "web-panel";
    public const string Api = "api";
    public const string ClientCli = "client-cli";
    public const string AgentTests = "agent-tests";
    public const char InstanceSeparator = ':';

    public PartCatalog() : this(
        [
            new SqlServerPart(),
            new MigrationServicePart(),
            new StorageApiPart(),
            new WebPanelPart(),
            new ApiPart(),
            new AgentRunTestsPart()
        ])
    {
    }

    public PartCatalog(IReadOnlyList<IPart> all)
    {
        All = all;
    }

    public IReadOnlyList<IPart> All { get; }

    public IReadOnlyList<string> Names => [.. All.Select(p => p.Name), ClientCli];

    // null for an unknown name; details are the ones of an entry of state.json
    public IPart? Find(string name, IReadOnlyDictionary<string, string>? details = null)
    {
        if (name.Equals(ClientCli, StringComparison.OrdinalIgnoreCase))
            return CliClientPart.Default;

        if (name.StartsWith(ClientCli + InstanceSeparator, StringComparison.OrdinalIgnoreCase))
            return CliClientPart.FromDetails(name, details);

        return All.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    public IPart Get(string name)
    {
        return Find(name) ?? throw new InvalidOperationException($"no part {name}; the parts: {string.Join(", ", Names)}");
    }
}
