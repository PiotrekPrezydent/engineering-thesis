using Dara.Measurements.Common;

namespace Dara.Measurements.Plans;

// provider:model or provider:model@endpoint of the option --model
public sealed record ModelChoice(string Provider, string Model, string? Endpoint)
{
    public const string Dev = "dev";

    public bool IsDev => Provider == Dev;

    public string Name => $"{Provider}:{Model}";

    public static ModelChoice Parse(string text)
    {
        if (text == Dev)
            return new ModelChoice(Dev, Dev, null);

        var at = text.IndexOf("@http", StringComparison.Ordinal);
        var name = at < 0 ? text : text[..at];
        var endpoint = at < 0 ? null : text[(at + 1)..];
        var colon = name.IndexOf(':');
        if (colon < 1 || colon == name.Length - 1 || name.Any(char.IsWhiteSpace))
            throw new Refusal($"--model is provider:model, provider:model@endpoint or dev, not {text}");

        return new ModelChoice(name[..colon].ToLowerInvariant(), name[(colon + 1)..], endpoint);
    }
}
