using System.Text.Encodings.Web;
using System.Text.Json;

namespace Dara.DevTools.Environment;

// hides the values of the secrets of the three .env files (and of the variables of the process with their names) in every
// line the tool prints: the logs, the errors of processes, the output of short commands. It catches only known values,
// literally and the way json writes them (a + of base64 as \u002B), as in GitHub Actions, so the tool never passes a
// secret a process does not need
public sealed class SecretRedactor
{
    public const string Mask = "***";

    // shorter values (a 1, a true) would cut the text everywhere
    private const int MinLength = 4;

    private readonly string[] _secrets;

    public SecretRedactor(IEnumerable<string> secrets)
    {
        _secrets = secrets.Where(s => s.Length >= MinLength).SelectMany(FormsOf).Distinct().OrderByDescending(s => s.Length).ToArray();
    }

    public static SecretRedactor From(EnvFileSet env)
    {
        var values = new List<string>();
        foreach (var file in env.All)
        {
            foreach (var key in file.Keys.Concat(EnvKeys.All).Distinct().Where(EnvKeys.IsSecret))
            {
                if (file.Get(key) is not { } value)
                    continue;

                values.Add(value);
                // a part of the connection string may be printed alone
                if (key.StartsWith("ConnectionStrings__", StringComparison.OrdinalIgnoreCase)
                    && EnvironmentCheck.SqlLogin(value).Password is { } password)
                    values.Add(password);
            }
        }

        return new SecretRedactor(values);
    }

    public string Redact(string line)
    {
        foreach (var secret in _secrets)
            line = line.Replace(secret, Mask, StringComparison.Ordinal);

        return line;
    }

    private static string[] FormsOf(string secret)
    {
        return [secret, JsonEncodedText.Encode(secret).Value, JsonEncodedText.Encode(secret, JavaScriptEncoder.UnsafeRelaxedJsonEscaping).Value];
    }
}
