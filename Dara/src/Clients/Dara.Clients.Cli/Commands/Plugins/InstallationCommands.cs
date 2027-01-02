using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Values;

namespace Dara.Clients.Cli.Commands.Plugins;

// the plugin installations of this client: install, the consent to an update, the settings and uninstall. The settings are
// sent as a whole list, so a change reads the installation first and sends the others back, also the outdated ones
public sealed class InstallationCommands(DaraClient client, PluginPrinter printer, ConsoleOutput output) : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("installs", "installs", "the plugin installations of this client", ListAsync),
        new("manifest", "manifest", "what the server tells this client to run, with the default and fixed values", ManifestAsync),
        new("install show", "install show <installationId>", "one installation with its settings and methods", ShowAsync),
        new("install", "install <pluginId>", "installs a plugin on this client", InstallAsync),
        new("install target", "install target <installationId> <releaseId> <documentationId>",
            "the consent to an update: the release and its documentation the client is to have from now on", TargetAsync),
        new("install disable", "install disable <installationId> <method>", "the model does not see the method", DisableAsync),
        new("install enable", "install enable <installationId> <method>", "the model sees the method again", EnableAsync),
        new("install default", "install default <installationId> <method> <parameter> <value>",
            "a value the model may leave out; text as typed, other types as json", DefaultAsync),
        new("install fixed", "install fixed <installationId> <method> <parameter> <value>",
            "a value the model does not see and cannot change; text as typed, other types as json", FixedAsync),
        new("install unset", "install unset <installationId> <method> <parameter>", "removes the value of a parameter", UnsetAsync),
        new("uninstall", "uninstall <installationId>", "removes a plugin installation from this client", UninstallAsync)
    ];

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintInstallations((await client.Api.Installations.ListAsync(cancellationToken)).Items);
    }

    private async Task ManifestAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintManifest((await client.Api.Installations.GetManifestAsync(cancellationToken)).Items);
    }

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var installationId = arguments.RequiredGuid("installationId");
        arguments.End();
        printer.PrintInstallation(await client.Api.Installations.GetAsync(installationId, cancellationToken));
    }

    private async Task InstallAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var pluginId = arguments.RequiredGuid("pluginId");
        arguments.End();
        var created = await client.Api.Installations.InstallAsync(pluginId, cancellationToken);
        output.Line($"plugin {pluginId} installed: installation {created.Id}; the client loads it when the manifest changes");
    }

    private async Task TargetAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var installationId = arguments.RequiredGuid("installationId");
        var releaseId = arguments.RequiredGuid("releaseId");
        var documentationId = arguments.RequiredGuid("documentationId");
        arguments.End();
        await client.Api.Installations.ChangeTargetAsync(installationId, releaseId, documentationId, cancellationToken);
        output.Line($"installation {installationId} goes to release {releaseId} with documentation {documentationId}");
    }

    private Task DisableAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var installationId = arguments.RequiredGuid("installationId");
        var method = arguments.RequiredText("method");
        arguments.End();
        return ChangeSettingsAsync(installationId, $"method {method} disabled", (installation, settings) =>
        {
            FindMethod(installation, method);
            settings.RemoveAll(s => s.MethodKey == method && s.ParameterName is null);
            settings.Add(new InstallationSettingRequest(InstallationSettingKinds.DisableMethod, method, null, null));
        }, cancellationToken);
    }

    private Task EnableAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var installationId = arguments.RequiredGuid("installationId");
        var method = arguments.RequiredText("method");
        arguments.End();
        return ChangeSettingsAsync(installationId, $"method {method} enabled", (_, settings) =>
        {
            if (settings.RemoveAll(s => s.MethodKey == method && s.Kind == InstallationSettingKinds.DisableMethod) == 0)
                throw new CommandUsageException($"the method {method} is not disabled");
        }, cancellationToken);
    }

    private Task DefaultAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        return SetValueAsync(arguments, InstallationSettingKinds.DefaultParameterValue, "default", cancellationToken);
    }

    private Task FixedAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        return SetValueAsync(arguments, InstallationSettingKinds.FixedParameterValue, "fixed", cancellationToken);
    }

    private Task UnsetAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var installationId = arguments.RequiredGuid("installationId");
        var method = arguments.RequiredText("method");
        var parameter = arguments.RequiredText("parameter");
        arguments.End();
        return ChangeSettingsAsync(installationId, $"value of {method} {parameter} removed", (_, settings) =>
        {
            if (settings.RemoveAll(s => s.MethodKey == method && s.ParameterName == parameter) == 0)
                throw new CommandUsageException($"the parameter {parameter} of {method} has no value");
        }, cancellationToken);
    }

    private async Task UninstallAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var installationId = arguments.RequiredGuid("installationId");
        arguments.End();
        await client.Api.Installations.UninstallAsync(installationId, cancellationToken);
        output.Line($"installation {installationId} removed");
    }

    private Task SetValueAsync(CommandArguments arguments, string kind, string what, CancellationToken cancellationToken)
    {
        var installationId = arguments.RequiredGuid("installationId");
        var method = arguments.RequiredText("method");
        var parameterName = arguments.RequiredText("parameter");
        var typed = arguments.Rest("value");
        return ChangeSettingsAsync(installationId, $"{what} value of {method} {parameterName} set", (installation, settings) =>
        {
            var parameter = FindMethod(installation, method).Parameters.FirstOrDefault(p => p.Name == parameterName)
                            ?? throw new CommandUsageException($"the method {method} has no parameter {parameterName}");
            settings.RemoveAll(s => s.MethodKey == method && s.ParameterName == parameterName);
            settings.Add(new InstallationSettingRequest(kind, method, parameterName, SettingValueReader.ToValueJson(parameter, typed)));
        }, cancellationToken);
    }

    private async Task ChangeSettingsAsync(Guid installationId, string done,
        Action<InstallationResponse, List<InstallationSettingRequest>> change, CancellationToken cancellationToken)
    {
        var installation = await client.Api.Installations.GetAsync(installationId, cancellationToken);
        var settings = installation.Settings
            .Select(s => new InstallationSettingRequest(s.Kind, s.MethodKey, s.ParameterName, s.ValueJson))
            .ToList();
        change(installation, settings);

        await client.Api.Installations.ChangeSettingsAsync(installationId, settings, cancellationToken);
        output.Line($"installation {installationId}: {done}");
    }

    // of the target release or, during an update, of the one that still works
    private static MethodResponse FindMethod(InstallationResponse installation, string method)
    {
        return installation.Methods.Concat(installation.InstalledMethods ?? []).FirstOrDefault(m => m.Key == method)
               ?? throw new CommandUsageException($"the release has no method {method}: install show {installation.Id}");
    }
}
