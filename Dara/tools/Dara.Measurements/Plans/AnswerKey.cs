using System.Security.Cryptography;
using System.Text.Json;
using Dara.Measurements.Common;

namespace Dara.Measurements.Plans;

// prompts.json: the prompts of the series with the steps of a correct plan
public sealed record AnswerKey(IReadOnlyList<PromptKey> Prompts, string Hash)
{
    public static AnswerKey Read()
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Plans", "prompts.json"));
        var prompts = JsonSerializer.Deserialize<List<PromptKey>>(bytes, new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
        })!;
        return new AnswerKey(prompts, Convert.ToHexString(SHA256.HashData(bytes))[..16]);
    }

    public PromptKey Prompt(string id) => Prompts.FirstOrDefault(p => p.Id == id) ?? throw new Refusal($"no prompt {id} in the answer key");
}

// Dev: the same request in the form of the dev provider, which makes one call at most
public sealed record PromptKey(string Id, string Category, string Text, IReadOnlyList<StepKey> Steps, string? Dev = null);

// any of Methods is correct; an argument outside Arguments must be absent or have its default value
public sealed record StepKey(string Device, IReadOnlyList<string> Methods, IReadOnlyDictionary<string, ArgumentKey> Arguments);
