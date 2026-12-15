namespace Dara.Modules.Groups.AgentRunTests.Providers;

// one model provider of the agent run tests: AgentTests__Provider<Number>__* of Dara/.env; the key never leaves the test, so
// the text of a slot leaves it out
public sealed record ProviderSlot(int Number, string? Provider, string? ApiKey, string? Model, Uri? Endpoint)
{
    public string VariableOf(string field) => $"AgentTests__Provider{Number}__{field}";

    public override string ToString()
    {
        var endpoint = Endpoint is null ? "" : $" at {Endpoint}";
        return $"slot {Number}: {Provider ?? "?"} {Model ?? "?"}{endpoint}";
    }
}
