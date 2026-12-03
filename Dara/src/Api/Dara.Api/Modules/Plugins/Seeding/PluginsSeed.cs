using System.Text.Json;
using Dara.Api.Common.Seeding;
using Dara.Api.Modules.Identity.Seeding;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Plugins.Domain.CollectionSubscribers.Rules;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Application.Collections.CreateCollection;
using Dara.Modules.Plugins.Application.Collections.SubscribeCollection;
using Dara.Modules.Plugins.Application.Installations.InstallPlugin;
using Dara.Modules.Plugins.Application.Installations.SetInstallationVariable;
using Dara.Modules.Plugins.Application.Plugins.AddPlugin;
using Dara.Modules.Plugins.Application.Plugins.BindParameter;
using Dara.Modules.Plugins.Application.Plugins.DefineVariable;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Api.Modules.Plugins.Seeding;

// a collection created by an account and subscribed by the accounts of Subscribers; the id is the collection id
[ManifestType("PluginCollections")]
public sealed record PluginCollection(Ref<User> Creator, string Name, string? Description, bool IsDefault, IReadOnlyList<Ref<User>> Subscribers) : IManifestType;

// a plugin of a collection from its .dll file (the sample plugins are copied next to the host, "$app:Plugins/..."); the
// seed reads the file and never runs it; the id is the plugin id
[ManifestType("Plugins")]
public sealed record Plugin(Ref<PluginCollection> Collection, string Name, SeedFile Assembly) : IManifestType;

// a variable of a plugin: Kind is String, Integer, Number or Boolean, Default its json value, Bindings the parameters
// of functions it fills; the id is the variable id
[ManifestType("PluginVariables")]
public sealed record PluginVariable(Ref<Plugin> Plugin, string Key, PluginVariableKind Kind, JsonElement Default, IReadOnlyList<PluginParameterBinding>? Bindings = null)
    : IManifestType;

public enum PluginVariableKind
{
    String,
    Integer,
    Number,
    Boolean
}

public sealed record PluginParameterBinding(string Function, string Parameter, BindingMode Mode);

// a plugin installed on a client with values of its variables (json values); the seed only assigns it: the device
// downloads and confirms it, then EnableSeededInstallationsHandler switches it on with all its functions once, as
// the owner would in the panel; the id is the installation id
[ManifestType("PluginInstallations")]
public sealed record PluginInstallation(Ref<Client> Client, Ref<Plugin> Plugin, IReadOnlyList<PluginVariableValue>? Variables = null) : IManifestType;

public sealed record PluginVariableValue(Ref<PluginVariable> Variable, JsonElement Value);

public sealed class PluginCollectionSeedHandler(IPluginsModule pluginsModule) : IManifestDeclarationHandler<PluginCollection>
{
    public async Task<Guid> HandleAsync(PluginCollection value, SeedContext context, CancellationToken cancellationToken)
    {
        var collectionId = await pluginsModule.ExecuteCommandAsync<CreateCollectionCommand, Guid>(
            new CreateCollectionCommand(value.Creator.Id, value.Name, value.Description, value.IsDefault));

        // the creator subscribes when the collection is created, so a subscription that exists is fine
        foreach (var subscriber in value.Subscribers)
        {
            try
            {
                await pluginsModule.ExecuteCommandAsync(new SubscribeCollectionCommand(subscriber.Id, collectionId));
            }
            catch (BuisnessRuleValidationException exception) when (exception.BrokenRule is CollectionCannotBeSubscribedTwiceRule)
            {
            }
        }

        return collectionId;
    }
}

public sealed class PluginSeedHandler(IPluginsModule pluginsModule) : IManifestDeclarationHandler<Plugin>
{
    public async Task<Guid> HandleAsync(Plugin value, SeedContext context, CancellationToken cancellationToken)
    {
        var assembly = await File.ReadAllBytesAsync(value.Assembly.Path, cancellationToken);
        return await pluginsModule.ExecuteCommandAsync<AddPluginCommand, Guid>(new AddPluginCommand(value.Collection.Id, value.Name, assembly));
    }
}

public sealed class PluginVariableSeedHandler(IPluginsModule pluginsModule) : IManifestDeclarationHandler<PluginVariable>
{
    public async Task<Guid> HandleAsync(PluginVariable value, SeedContext context, CancellationToken cancellationToken)
    {
        TypeDescription type = value.Kind switch
        {
            PluginVariableKind.String => new StringType(),
            PluginVariableKind.Integer => new IntegerType(),
            PluginVariableKind.Number => new NumberType(),
            _ => new BooleanType()
        };

        var variableId = await pluginsModule.ExecuteCommandAsync<DefineVariableCommand, Guid>(
            new DefineVariableCommand(value.Plugin.Id, value.Key, type, value.Default.GetRawText()));

        foreach (var binding in value.Bindings ?? [])
            await pluginsModule.ExecuteCommandAsync(new BindParameterCommand(value.Plugin.Id, binding.Function, binding.Parameter, variableId, binding.Mode));

        return variableId;
    }
}

public sealed class PluginInstallationSeedHandler(IPluginsModule pluginsModule, SeededInstallations seeded) : IManifestDeclarationHandler<PluginInstallation>
{
    public async Task<Guid> HandleAsync(PluginInstallation value, SeedContext context, CancellationToken cancellationToken)
    {
        var installationId = await pluginsModule.ExecuteCommandAsync<InstallPluginCommand, Guid>(new InstallPluginCommand(value.Client.Id, value.Plugin.Id));

        foreach (var variable in value.Variables ?? [])
            await pluginsModule.ExecuteCommandAsync(new SetInstallationVariableCommand(installationId, variable.Variable.Id, variable.Value.GetRawText()));

        seeded.Add(value.Client.Id, installationId);
        return installationId;
    }
}
