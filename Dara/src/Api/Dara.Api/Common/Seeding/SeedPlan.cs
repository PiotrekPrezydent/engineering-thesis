using System.Text.Json;

namespace Dara.Api.Common.Seeding;

// one key of the seed: its manifest type, the module file that defines it, its raw value and the keys it references
public sealed record SeedDeclaration(string Key, SeedTypeRegistration Type, string File, JsonElement Value, IReadOnlyList<string> References);

// every error of a seed folder, each with its file and key; the start stops before the seed
public sealed class SeedValidationException(string folder, IReadOnlyList<string> errors)
    : Exception($"the seed folder {folder} has {errors.Count} error(s):{Environment.NewLine}  " + string.Join(Environment.NewLine + "  ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}

// a seed that could not run (a database that is not empty, a module that failed a message, a timeout)
public sealed class SeedException(string message, Exception? inner = null) : Exception(message, inner);

// a valid seed folder: seed-manifest.json lists the keys per section with KeyPrefix, the *.seed.json files of the
// folder define every key exactly once; Levels hold the keys in the order of their references (a level references
// only earlier levels), each level in the order of the manifest
public sealed class SeedPlan
{
    public const string ManifestFile = "seed-manifest.json";
    public const string ModuleFilePattern = "*.seed.json";
    private const string KeyPrefixProperty = "KeyPrefix";

    public string Folder { get; }
    public string KeyPrefix { get; }
    public IReadOnlyList<IReadOnlyList<SeedDeclaration>> Levels { get; }

    private SeedPlan(string folder, string keyPrefix, IReadOnlyList<IReadOnlyList<SeedDeclaration>> levels)
    {
        Folder = folder;
        KeyPrefix = keyPrefix;
        Levels = levels;
    }

    // a reader of values with the ids keys got so far
    public SeedValueReader Reader(IConfiguration configuration, Func<string, Guid> idOf)
    {
        var keyTypes = Levels.SelectMany(l => l).ToDictionary(d => d.Key, d => d.Type);
        return new SeedValueReader(KeyPrefix, Folder, configuration, keyTypes, idOf);
    }

    // reads and checks the whole folder, every value included; throws SeedValidationException with all errors
    public static SeedPlan Load(string folder, IEnumerable<SeedTypeRegistration> registrations, IConfiguration configuration)
    {
        folder = Path.GetFullPath(folder);
        var errors = new List<string>();

        var sections = new Dictionary<string, SeedTypeRegistration>(StringComparer.Ordinal);
        foreach (var registration in registrations)
        {
            if (!sections.TryAdd(registration.Section, registration))
                throw new InvalidOperationException($"two manifest types have the section {registration.Section}");
        }

        if (!Directory.Exists(folder))
            throw new SeedValidationException(folder, [$"{folder}: the folder does not exist"]);

        var manifest = ReadManifest(folder, sections, errors);
        if (manifest is null)
            throw new SeedValidationException(folder, errors);

        var (keyPrefix, keys) = manifest.Value;
        var values = ReadModuleFiles(folder, keyPrefix, keys, errors);

        foreach (var key in keys.Keys.Where(k => !values.ContainsKey(k)))
            errors.Add($"{ManifestFile}: {keyPrefix}{key} ({keys[key].Section}) is not defined in any {ModuleFilePattern}");

        var declarations = new List<SeedDeclaration>();
        foreach (var (key, registration) in keys)
        {
            if (!values.TryGetValue(key, out var defined))
                continue;

            var references = new List<string>();
            CollectReferences(defined.Value, keyPrefix, references);
            foreach (var reference in references.Where(r => !keys.ContainsKey(r)).Distinct())
                errors.Add($"{defined.File}: {keyPrefix}{key}: {keyPrefix}{reference} is not a key of {ManifestFile}");

            declarations.Add(new SeedDeclaration(key, registration, defined.File, defined.Value, references.Where(keys.ContainsKey).Distinct().ToList()));
        }

        // every value once, with empty ids: types, references of the right section, $env: values and files
        var reader = new SeedValueReader(keyPrefix, folder, configuration, keys, _ => Guid.Empty);
        foreach (var declaration in declarations)
        {
            try
            {
                reader.Read(declaration.Value, declaration.Type.Type);
            }
            catch (JsonException exception)
            {
                errors.Add($"{declaration.File}: {keyPrefix}{declaration.Key}: {Describe(exception)}");
            }
        }

        var levels = Sort(declarations, keyPrefix, errors);

        if (errors.Count > 0)
            throw new SeedValidationException(folder, errors);

        return new SeedPlan(folder, keyPrefix, levels);
    }

    // KeyPrefix and the sections with their keys; a key is unique in the whole manifest
    private static (string KeyPrefix, Dictionary<string, SeedTypeRegistration> Keys)? ReadManifest(string folder,
        IReadOnlyDictionary<string, SeedTypeRegistration> sections, List<string> errors)
    {
        var path = Path.Combine(folder, ManifestFile);
        if (!File.Exists(path))
        {
            errors.Add($"{ManifestFile}: the file does not exist in {folder}");
            return null;
        }

        using var document = Parse(path, ManifestFile, errors);
        if (document is null)
            return null;

        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"{ManifestFile}: the manifest is not a json object");
            return null;
        }

        string? keyPrefix = null;
        var keys = new Dictionary<string, SeedTypeRegistration>(StringComparer.Ordinal);
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (property.Name == KeyPrefixProperty)
            {
                keyPrefix = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
                continue;
            }

            if (!sections.TryGetValue(property.Name, out var registration))
            {
                errors.Add($"{ManifestFile}: unknown section {property.Name} (known: {string.Join(", ", sections.Keys.Order())})");
                continue;
            }

            if (property.Value.ValueKind != JsonValueKind.Array)
            {
                errors.Add($"{ManifestFile}: {property.Name} is not a list of keys");
                continue;
            }

            foreach (var item in property.Value.EnumerateArray())
            {
                var key = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
                if (string.IsNullOrWhiteSpace(key))
                    errors.Add($"{ManifestFile}: {property.Name} has a key that is not a non-empty string");
                else if (!keys.TryAdd(key, registration))
                    errors.Add($"{ManifestFile}: the key {key} is listed twice ({keys[key].Section}, {property.Name})");
            }
        }

        if (string.IsNullOrEmpty(keyPrefix))
        {
            errors.Add($"{ManifestFile}: {KeyPrefixProperty} is missing or not a non-empty string (e.g. \"$ref:\")");
            return null;
        }

        return (keyPrefix, keys);
    }

    // every property of a module file is "<KeyPrefix><key>" of a key of the manifest, defined once in the folder
    private static Dictionary<string, (string File, JsonElement Value)> ReadModuleFiles(string folder, string keyPrefix,
        IReadOnlyDictionary<string, SeedTypeRegistration> keys, List<string> errors)
    {
        var values = new Dictionary<string, (string File, JsonElement Value)>(StringComparer.Ordinal);
        var files = Directory.GetFiles(folder, ModuleFilePattern).Order(StringComparer.Ordinal).ToList();
        if (files.Count == 0)
            errors.Add($"{folder}: no {ModuleFilePattern} file");

        foreach (var path in files)
        {
            var file = Path.GetFileName(path);
            using var document = Parse(path, file, errors);
            if (document is null)
                continue;

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                errors.Add($"{file}: the file is not a json object");
                continue;
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!property.Name.StartsWith(keyPrefix, StringComparison.Ordinal))
                {
                    errors.Add($"{file}: {property.Name} does not start with {keyPrefix}");
                    continue;
                }

                var key = property.Name[keyPrefix.Length..];
                if (!keys.ContainsKey(key))
                    errors.Add($"{file}: {property.Name} is not a key of {ManifestFile}");
                else if (values.TryGetValue(key, out var first))
                    errors.Add($"{file}: {property.Name} is already defined in {first.File}");
                else
                    values.Add(key, (file, property.Value.Clone()));
            }
        }

        return values;
    }

    private static JsonDocument? Parse(string path, string file, List<string> errors)
    {
        try
        {
            return JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException exception)
        {
            errors.Add($"{file}: not valid json ({Describe(exception)})");
            return null;
        }
    }

    // keys of every string with the prefix anywhere in the value, independent of the types (TASK-ENG-060-D01)
    private static void CollectReferences(JsonElement value, string keyPrefix, List<string> references)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                var text = value.GetString()!;
                if (text.StartsWith(keyPrefix, StringComparison.Ordinal))
                    references.Add(text[keyPrefix.Length..]);
                break;
            case JsonValueKind.Object:
                foreach (var property in value.EnumerateObject())
                    CollectReferences(property.Value, keyPrefix, references);
                break;
            case JsonValueKind.Array:
                foreach (var item in value.EnumerateArray())
                    CollectReferences(item, keyPrefix, references);
                break;
        }
    }

    // levels of the graph of references (Kahn); what is left after the last level is a cycle
    private static IReadOnlyList<IReadOnlyList<SeedDeclaration>> Sort(IReadOnlyList<SeedDeclaration> declarations, string keyPrefix, List<string> errors)
    {
        var levels = new List<IReadOnlyList<SeedDeclaration>>();
        var done = new HashSet<string>(StringComparer.Ordinal);
        var left = declarations.ToList();

        while (left.Count > 0)
        {
            var level = left.Where(d => d.References.All(done.Contains)).ToList();
            if (level.Count == 0)
            {
                errors.Add(DescribeCycle(left, keyPrefix));
                break;
            }

            levels.Add(level);
            foreach (var declaration in level)
                done.Add(declaration.Key);
            left.RemoveAll(d => done.Contains(d.Key));
        }

        return levels;
    }

    // walks references among the keys that are left until a key repeats
    private static string DescribeCycle(IReadOnlyList<SeedDeclaration> left, string keyPrefix)
    {
        var byKey = left.ToDictionary(d => d.Key);
        var path = new List<string>();
        var current = left[0];
        while (!path.Contains(current.Key))
        {
            path.Add(current.Key);
            current = byKey[current.References.First(byKey.ContainsKey)];
        }

        var cycle = path.Skip(path.IndexOf(current.Key)).Append(current.Key).Select(k => keyPrefix + k);
        return $"{byKey[current.Key].File}: references form a cycle: {string.Join(" -> ", cycle)}";
    }

    // the message of the serializer with the json path, never the value
    private static string Describe(JsonException exception)
    {
        var message = exception.Message;
        return exception.Path is { Length: > 1 } path && !message.Contains(path) ? $"{message} (at {path})" : message;
    }
}
