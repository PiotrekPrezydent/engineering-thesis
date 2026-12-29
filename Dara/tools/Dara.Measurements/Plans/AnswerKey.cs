using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dara.Measurements.Common;

namespace Dara.Measurements.Plans;

// a set of prompts with the steps of a correct plan and with what does not change the effect of a plan. Patterns: a text
// that the server accepts but the function refuses, by Plugin.Method.parameter, the same way as in Harmless
public sealed record AnswerKey(
    int Repetitions,
    IReadOnlyList<string> ReadOnly,
    IReadOnlyList<string> Harmless,
    IReadOnlyDictionary<string, string> HarmlessValues,
    IReadOnlyDictionary<string, string> Patterns,
    IReadOnlyList<PromptKey> Prompts)
{
    public const string DefaultSet = "prompts";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true
    };

    // of the whole file, so a series never goes on with another key
    [JsonIgnore]
    public string Hash { get; private init; } = "";

    public static AnswerKey Read(string set)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Plans");
        var sets = Directory.GetFiles(folder, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).ToList();
        if (!sets.Contains(set))
            throw new Refusal($"no set {set}; known: {string.Join(", ", sets)}");

        var bytes = File.ReadAllBytes(Path.Combine(folder, set + ".json"));
        return JsonSerializer.Deserialize<AnswerKey>(bytes, Json)! with { Hash = Convert.ToHexString(SHA256.HashData(bytes))[..16] };
    }

    public PromptKey Prompt(string id) => Prompts.FirstOrDefault(p => p.Id == id) ?? throw new Refusal($"no prompt {id} in the answer key");
}

// Alternatives: other whole plans that are correct too
public sealed record PromptKey(string Id, string Category, string Text, IReadOnlyList<StepKey> Steps, IReadOnlyList<IReadOnlyList<StepKey>>? Alternatives = null)
{
    [JsonIgnore]
    public IReadOnlyList<IReadOnlyList<StepKey>> CorrectPlans => [Steps, .. Alternatives ?? []];
}

// any of Methods is correct; an argument outside Arguments must be absent or have its default value
public sealed record StepKey(string Device, IReadOnlyList<string> Methods, IReadOnlyDictionary<string, ArgumentKey> Arguments);
