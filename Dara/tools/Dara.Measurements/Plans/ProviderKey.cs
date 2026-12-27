using Dara.Measurements.Common;

namespace Dara.Measurements.Plans;

// the api key of a provider from a variable of this process. It goes only to the measured server, which keeps it encrypted in
// the databases of the series: never to a file of the results, to the output or to the environment of the servers
public sealed record ProviderKey(string Provider, string Value)
{
    public static string VariableOf(string provider) => provider switch
    {
        "google" => "GEMINI_API_KEY",
        "openai" => "OPENAI_API_KEY",
        _ => throw new Refusal($"no provider {provider}, the server has google and openai")
    };

    // one key for all models of a provider; only an own server compatible with openai may work without one
    public static IReadOnlyList<ProviderKey> Take(IReadOnlyList<ModelChoice> models)
    {
        var keys = new List<ProviderKey>();
        foreach (var own in models.GroupBy(m => m.Provider))
        {
            var variable = VariableOf(own.Key);
            var value = Environment.GetEnvironmentVariable(variable);
            Environment.SetEnvironmentVariable(variable, null);
            if (!string.IsNullOrWhiteSpace(value))
                keys.Add(new ProviderKey(own.Key, value.Trim()));
            else if (own.Any(m => m.Endpoint is null))
                throw new Refusal($"{variable} is not set in the environment of this process");
        }

        return keys;
    }

    public override string ToString() => $"key of {Provider}";
}
