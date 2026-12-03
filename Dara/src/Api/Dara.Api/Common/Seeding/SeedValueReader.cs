using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dara.Api.Common.Seeding;

// reads values of module files into their manifest types: "<KeyPrefix><key>" only in Ref<T> fields, "$env:NAME" (or
// "$env:NAME?", empty when not set) in string fields from the configuration, "$app:<path>" or a relative path in
// SeedFile fields; an unknown property, a missing one or a null where the type has none is an error. Messages never
// carry a value, so no secret gets into the log
public sealed class SeedValueReader
{
    public const string EnvPrefix = "$env:";
    public const string AppPrefix = "$app:";

    private readonly string _keyPrefix;
    private readonly string _folder;
    private readonly IConfiguration _configuration;
    private readonly IReadOnlyDictionary<string, SeedTypeRegistration> _keyTypes;
    private readonly Func<string, Guid> _idOf;

    public JsonSerializerOptions Options { get; }

    // idOf gives the id of a key seeded before; validation passes Guid.Empty for every key
    public SeedValueReader(string keyPrefix, string folder, IConfiguration configuration, IReadOnlyDictionary<string, SeedTypeRegistration> keyTypes,
        Func<string, Guid> idOf)
    {
        _keyPrefix = keyPrefix;
        _folder = folder;
        _configuration = configuration;
        _keyTypes = keyTypes;
        _idOf = idOf;

        Options = new JsonSerializerOptions
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            Converters = { new StringConverter(this), new FileConverter(this), new RefConverterFactory(this), new JsonStringEnumConverter() }
        };
    }

    public IManifestType Read(JsonElement value, Type type)
    {
        return (IManifestType)(value.Deserialize(type, Options) ?? throw new JsonException("the value is null"));
    }

    private string ReadString(ref Utf8JsonReader reader)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException($"expected a string, found {reader.TokenType}");
        return reader.GetString()!;
    }

    private string ResolveString(string text)
    {
        if (text.StartsWith(_keyPrefix, StringComparison.Ordinal))
            throw new JsonException($"a reference ({_keyPrefix}...) fits only a field of a reference type");
        if (text.StartsWith(AppPrefix, StringComparison.Ordinal))
            throw new JsonException($"{AppPrefix} fits only a file field");
        if (!text.StartsWith(EnvPrefix, StringComparison.Ordinal))
            return text;

        var name = text[EnvPrefix.Length..];
        var optional = name.EndsWith('?');
        if (optional)
            name = name[..^1];

        // NAME__PART is the configuration key NAME:PART, like environment variables
        var value = _configuration[name.Replace("__", ":")];
        if (string.IsNullOrEmpty(value) && !optional)
            throw new JsonException($"{EnvPrefix}{name} is not set (.env next to the api or --{name.Replace("__", ":")} on the command line)");
        return value ?? "";
    }

    private SeedFile ResolveFile(string text)
    {
        string path;
        if (text.StartsWith(AppPrefix, StringComparison.Ordinal))
            path = Path.Combine(AppContext.BaseDirectory, text[AppPrefix.Length..]);
        else if (text.StartsWith(_keyPrefix, StringComparison.Ordinal) || text.StartsWith(EnvPrefix, StringComparison.Ordinal))
            throw new JsonException($"a file is \"{AppPrefix}<path>\" or a path relative to the seed folder");
        else
            path = Path.Combine(_folder, text);

        path = Path.GetFullPath(path);
        if (!File.Exists(path))
            throw new JsonException($"the file {text} does not exist ({path})");
        return new SeedFile(path);
    }

    private object ResolveRef(string text, Type target)
    {
        if (!text.StartsWith(_keyPrefix, StringComparison.Ordinal))
            throw new JsonException($"a reference starts with {_keyPrefix}");

        var key = text[_keyPrefix.Length..];
        // an unknown key is reported once, by the graph of references
        if (_keyTypes.TryGetValue(key, out var registration) && registration.Type != target)
        {
            var expected = _keyTypes.Values.FirstOrDefault(r => r.Type == target)?.Section ?? target.Name;
            throw new JsonException($"{text} is a key of {registration.Section}, this field takes a key of {expected}");
        }

        var id = registration is null ? Guid.Empty : _idOf(key);
        return Activator.CreateInstance(typeof(Ref<>).MakeGenericType(target), key, id)!;
    }

    private sealed class StringConverter(SeedValueReader owner) : JsonConverter<string>
    {
        public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return owner.ResolveString(owner.ReadString(ref reader));
        }

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value);
        }
    }

    private sealed class FileConverter(SeedValueReader owner) : JsonConverter<SeedFile>
    {
        public override SeedFile Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return owner.ResolveFile(owner.ReadString(ref reader));
        }

        public override void Write(Utf8JsonWriter writer, SeedFile value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.Path);
        }
    }

    private sealed class RefConverterFactory(SeedValueReader owner) : JsonConverterFactory
    {
        public override bool CanConvert(Type typeToConvert)
        {
            return typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(Ref<>);
        }

        public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        {
            return (JsonConverter)Activator.CreateInstance(typeof(RefConverter<>).MakeGenericType(typeToConvert.GetGenericArguments()[0]), owner)!;
        }
    }

    private sealed class RefConverter<T>(SeedValueReader owner) : JsonConverter<Ref<T>> where T : IManifestType
    {
        public override Ref<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return (Ref<T>)owner.ResolveRef(owner.ReadString(ref reader), typeof(T));
        }

        public override void Write(Utf8JsonWriter writer, Ref<T> value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(owner._keyPrefix + value.Key);
        }
    }
}
