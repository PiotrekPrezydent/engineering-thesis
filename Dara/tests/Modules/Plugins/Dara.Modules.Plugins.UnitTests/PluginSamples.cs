using Dara.BuildingBlocks.Domain.Exceptions;
using System.Runtime.CompilerServices;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Plugins.Signatures;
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

    public static ParameterSignature Parameter(string name, TypeDescriptor? type = null, bool isRequired = true, string? defaultJson = null)
        => new(name, type ?? Text, isRequired, defaultJson);

    public static MethodSignature Method(string className, string methodName, params ParameterSignature[] parameters)
        => new($"Dara.Samples.{className}", methodName, parameters, null);

    // Files.Save(string path, string content, bool overwrite = false) returning bool
    public static MethodSignature SaveFile => Method("Files", "Save",
        Parameter("path"),
        Parameter("content"),
        Parameter("overwrite", Boolean, false, "false")) with { ReturnType = Boolean };

    public static AssemblyContents Contents(char hash = 'a', IReadOnlyList<MethodSignature>? methods = null)
        => new(Hash(hash), methods ?? [SaveFile]);

    public static MethodDocumentation Describe(string methodKey, string description, params ParameterDocumentation[] parameters)
        => new(methodKey, description, parameters);

    public static ParameterDocumentation DescribeParameter(string name, string description = "", bool isConfigurable = false, bool isHidden = false)
        => new(name, description, isConfigurable, isHidden);

    public static FileStorageServer Server(string name = "Dara storage")
        => FileStorageServer.Register(new FileStorageServerId(Guid.NewGuid()), User(), name, "dara-storage", "http://localhost:5290/dara-plugins", new EncryptedAuthConfig("encrypted"));

    // the server a sample plugin was added to, so a test can upload a release without carrying it
    private static readonly ConditionalWeakTable<Plugin, FileStorageServer> Servers = new();

    public static Plugin AddSample(this FileStorageServer server, string name = "Files", AssemblyContents? contents = null,
        IReadOnlyList<Plugin>? ownerPlugins = null, UserId? ownerId = null, IReadOnlyList<MethodDocumentation>? documentation = null)
    {
        var plugin = Plugin.Create(server, ownerId ?? server.OwnerId, ownerPlugins ?? [], name, null, contents ?? Contents(), documentation);
        Servers.AddOrUpdate(plugin, server);
        return plugin;
    }

    public static FileStorageServer ServerOf(Plugin plugin) => Servers.TryGetValue(plugin, out var server)
        ? server
        : throw new InvalidOperationException("Plugin was not made by AddSample");

    public static void Upload(this Plugin plugin, AssemblyContents contents, IReadOnlyList<MethodDocumentation>? documentation = null)
        => plugin.UploadRelease(ServerOf(plugin), contents, documentation);

    public static Plugin Sample(AssemblyContents? contents = null, IReadOnlyList<MethodDocumentation>? documentation = null)
        => Server().AddSample(contents: contents, documentation: documentation);

    public static void AssertBroken<TRule>(Action action) where TRule : IBusinessRule
    {
        var exception = Assert.Throws<BusinessRuleValidationException>(action);
        Assert.IsType<TRule>(exception.BrokenRule);
    }
}
