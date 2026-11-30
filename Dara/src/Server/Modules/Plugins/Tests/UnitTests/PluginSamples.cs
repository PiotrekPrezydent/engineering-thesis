using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Modules.Plugins.UnitTests;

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

    public static PluginCollection Collection(string name = "Home", bool isDefault = false)
        => PluginCollection.Create(User(), name, null, isDefault);

    public static Plugin AddSample(this PluginCollection collection, string name = "Files", AssemblyContents? contents = null,
        IReadOnlyList<Plugin>? collectionPlugins = null)
        => collection.AddPlugin(collectionPlugins ?? [], name, contents ?? Contents());

    public static Plugin Sample(AssemblyContents? contents = null) => Collection().AddSample(contents: contents);

    public static void AssertBroken<TRule>(Action action) where TRule : IBuisnessRule
    {
        var exception = Assert.Throws<BuisnessRuleValidationException>(action);
        Assert.IsType<TRule>(exception.BrokenRule);
    }
}
