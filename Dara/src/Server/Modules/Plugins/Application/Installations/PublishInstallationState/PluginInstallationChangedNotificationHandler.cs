using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Server.Modules.Plugins.Application.Types;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Dara.Server.Modules.Plugins.Integration;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.Application.Installations.PublishInstallationState;

// runs in the outbox loop after the save: publishes the current state of the installation and tells the client
public class PluginInstallationChangedNotificationHandler : IDomainEventNotificationHandler<PluginInstallationChangedNotification>
{
    private readonly IReadModel _readModel;
    private readonly IEventBus _eventBus;

    public PluginInstallationChangedNotificationHandler(IReadModel readModel, IEventBus eventBus)
    {
        _readModel = readModel;
        _eventBus = eventBus;
    }

    public async Task HandleAsync(PluginInstallationChangedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        var installation = await _readModel
            .Query<PluginInstallation>()
            .Include(i => i.Functions)
            .SingleOrDefaultAsync(i => i.Id == domainEvent.InstallationId);

        // removed in the same save as its last change; a late notification repeats the newer state
        var version = installation?.Version ?? domainEvent.Version;
        var functions = installation is null ? [] : await ToToolsAsync(installation);

        await _eventBus.PublishAsync(new InstalledPluginFunctionsChangedIntegrationEvent(
            notification.NotificationId, domainEvent.OccuredOn, domainEvent.ClientId.Value, domainEvent.InstallationId.Value, version, functions));
        await _eventBus.PublishAsync(new ClientPluginsChangedIntegrationEvent(
            Guid.NewGuid(), domainEvent.OccuredOn, domainEvent.ClientId.Value));
    }

    private async Task<IReadOnlyList<ToolDto>> ToToolsAsync(PluginInstallation installation)
    {
        var available = installation.GetAvailableFunctions();
        if (available.Count == 0)
        {
            return [];
        }

        var plugin = await _readModel
            .Query<Plugin>()
            .Include(p => p.Releases)
            .Include(p => p.Variables)
            .SingleAsync(p => p.Id == installation.PluginId);
        var release = plugin.FindRelease(installation.InstalledReleaseId!)!;

        return available
            .Select(f => ToTool(installation, plugin, f, release.FindFunction(f.FunctionName)!))
            .ToList();
    }

    private static ToolDto ToTool(PluginInstallation installation, Plugin plugin, InstalledFunction function, FunctionSignature signature)
    {
        var documentation = plugin.FindDocumentation(function.FunctionName);
        var parameters = new List<ToolParameterDto>();

        foreach (var parameter in signature.Parameters)
        {
            var documented = documentation?.FindParameter(parameter.Name);
            var variable = documented?.Binding is { } binding ? plugin.FindVariable(binding.VariableId) : null;
            var description = documented?.Description ?? "";
            var type = TypeDtoMapper.ToDto(parameter.Type);

            switch (documented?.Binding?.Mode)
            {
                case BindingMode.Fixed when variable is not null:
                    break;
                case BindingMode.Preset when variable is not null:
                    parameters.Add(new ToolParameterDto(parameter.Name, description, type, false, installation.GetVariableValue(variable)));
                    break;
                default:
                    parameters.Add(new ToolParameterDto(parameter.Name, description, type, parameter.IsRequired, parameter.DefaultJson));
                    break;
            }
        }

        return new ToolDto(
            function.Id.Value,
            function.FunctionName,
            documentation?.Description ?? "",
            parameters,
            signature.Returns is null ? null : TypeDtoMapper.ToDto(signature.Returns));
    }
}
