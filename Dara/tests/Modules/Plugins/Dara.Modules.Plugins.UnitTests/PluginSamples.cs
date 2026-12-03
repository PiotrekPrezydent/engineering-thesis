using Dara.BuildingBlocks.Domain;
using Dara.BuildingBlocks.Domain.Exceptions;
using System.Runtime.CompilerServices;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.PluginCollections;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.UnitTests;

// small valid plugins for the rule tests, each test breaks one thing
internal static class PluginSamples
{
    public static readonly StringType Text = new();
    public static readonly IntegerType Integer = new();
    public static readonly BooleanType Boolean = new();

    public static UserId User() => new(Guid.NewGuid());

    public static string Hash(char digit) => new(digit, 64);

    public static ParameterSignature Parameter(string name, TypeDescription? type = null, bool isRequired = true, string? defaultJson = null)
        => new(name, type ?? Text, isRequired, defaultJson);

    public static FunctionSignature Function(string className, string methodName, params ParameterSignature[] parameters)
        => new($"Dara.Samples.{className}", methodName, parameters, null);

    // Files.Save(string path, string content, bool overwrite = false) returning bool
    public static FunctionSignature SaveFile => Function("Files", "Save",
        Parameter("path"),
        Parameter("content"),
        Parameter("overwrite", Boolean, false, "false")) with { Returns = Boolean };

    public static AssemblyContents Contents(char hash = 'a', IReadOnlyList<FunctionSignature>? functions = null,
        IReadOnlyList<FunctionHint>? hints = null, string version = "1.0.0")
        => new(Hash(hash), version, functions ?? [SaveFile], hints ?? []);

    public static FileStorageServer Server(bool isDefault = true)
        => FileStorageServer.Create("Dara storage", "dara-storage", "http://localhost:5290/dara-plugins", @"{""apiKey"":""key""}", isDefault);

    public static PluginCollection Collection(string name = "Home", bool isDefault = false, FileStorageServer? server = null)
        => PluginCollection.Create(User(), name, null, server ?? Server(), isDefault);

    // the collection a sample plugin was added to, so a test can upload a release without carrying it
    private static readonly ConditionalWeakTable<Plugin, PluginCollection> Collections = new();

    public static Plugin AddSample(this PluginCollection collection, string name = "Files", AssemblyContents? contents = null,
        IReadOnlyList<Plugin>? collectionPlugins = null)
    {
        var plugin = collection.AddPlugin(collectionPlugins ?? [], name, contents ?? Contents());
        Collections.AddOrUpdate(plugin, collection);
        return plugin;
    }

    public static PluginCollection CollectionOf(Plugin plugin) => Collections.TryGetValue(plugin, out var collection)
        ? collection
        : throw new InvalidOperationException("Plugin was not made by AddSample");

    public static void Upload(this Plugin plugin, AssemblyContents contents) => plugin.UploadRelease(CollectionOf(plugin), contents);

    public static Plugin Sample(AssemblyContents? contents = null) => Collection().AddSample(contents: contents);

    public static void AssertBroken<TRule>(Action action) where TRule : IBuisnessRule
    {
        var exception = Assert.Throws<BuisnessRuleValidationException>(action);
        Assert.IsType<TRule>(exception.BrokenRule);
    }
}
