using Microsoft.Extensions.Configuration;

namespace Dara.BuildingBlocks.Infrastructure.Secrets;

// one section for the secrets of every module; it is named after the api keys of Groups, the first secrets it protected, so the
// variable an operator already has keeps working. The keys come from the .env file only in development, elsewhere from a store
// of secrets. A class, because the text of a record would show the keys
public class SecretProtectionOptions
{
    public const string SectionName = "Modules:Groups:ApiKeyProtection";

    // 32 bytes in base64, without it no module that keeps secrets starts
    public string Key { get; init; } = "";

    // written into every encrypted text; a new key needs a new version
    public int KeyVersion { get; init; } = 1;

    // the replaced keys by their version, only for reading; a key may go when nothing is encrypted with it any more
    public IReadOnlyDictionary<int, string> PreviousKeys { get; init; } = new Dictionary<int, string>();

    // the binder skips an entry it cannot read, here it stops the start. A message never has the value of a key
    public static SecretProtectionOptions Read(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        return new SecretProtectionOptions
        {
            Key = section[nameof(Key)] ?? "",
            KeyVersion = section[nameof(KeyVersion)] is { Length: > 0 } version ? ReadVersion(version, $"{SectionName}:{nameof(KeyVersion)}") : 1,
            PreviousKeys = section.GetSection(nameof(PreviousKeys)).GetChildren()
                .ToDictionary(k => ReadVersion(k.Key, $"The name of {k.Path}"), k => k.Value ?? "")
        };
    }

    private static int ReadVersion(string text, string name)
    {
        return int.TryParse(text, out var version) && version > 0
            ? version
            : throw new InvalidOperationException($"{name} must be a key version, a whole number from 1");
    }
}
