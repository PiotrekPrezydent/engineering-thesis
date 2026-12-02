using Dara.Server.Apps.API.Common.Notifications;
using Dara.Server.Apps.API.Common.Seeding;
using Dara.Server.Modules.Plugins.Application;
using Dara.Server.Modules.Plugins.Application.Installations.EnableInstallation;
using Dara.Server.Modules.Plugins.Application.Installations.EnableInstallationFunction;
using Dara.Server.Modules.Plugins.Application.Installations.GetClientInstallations;
using Dara.Server.Modules.Plugins.Integration;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Apps.API.Modules.Plugins.Notifications;

// only with the seed on: a seeded installation is switched on with all its functions once, after the device confirmed
// it, as the owner would in the panel; the seed itself confirms nothing for a client (ADR-0029 point 8, TASK-ENG-047-D02)
public class EnableSeededInstallationsHandler : IHubNotificationHandler<ClientPluginsChangedIntegrationEvent>
{
    // a cascade of the confirmation (a republished state) may save the installation between the read and the change
    private const int MaxAttempts = 5;

    private readonly SeedEnvironment _environment;
    private readonly SeededInstallations _seeded;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<EnableSeededInstallationsHandler> _logger;

    public EnableSeededInstallationsHandler(SeedEnvironment environment, SeededInstallations seeded, IServiceScopeFactory scopes,
        ILogger<EnableSeededInstallationsHandler> logger)
    {
        _environment = environment;
        _seeded = seeded;
        _scopes = scopes;
        _logger = logger;
    }

    public async Task HandleAsync(ClientPluginsChangedIntegrationEvent notification, CancellationToken cancellationToken)
    {
        if (!_environment.Enabled || _seeded.IsEmpty)
            return;

        var waiting = _seeded.WaitingOn(notification.ClientId);
        if (waiting.Count == 0)
            return;

        try
        {
            await EnableConfirmedAsync(notification.ClientId, waiting);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // the next change of the client tries again; the notifications of other clients go on
            _logger.LogWarning(exception, "Seeded installations of client {ClientId} were not enabled", notification.ClientId);
        }
    }

    private async Task EnableConfirmedAsync(Guid clientId, IReadOnlySet<Guid> waiting)
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var scope = _scopes.CreateAsyncScope();
            var plugins = scope.ServiceProvider.GetRequiredService<IPluginsModule>();
            try
            {
                var installations = await plugins.ExecuteQueryAsync<GetClientInstallationsQuery, IReadOnlyList<InstallationDto>>(
                    new GetClientInstallationsQuery(clientId));

                // uninstalled before the device confirmed it
                foreach (var gone in waiting.Except(installations.Select(i => i.Id)))
                    _seeded.Remove(gone);

                foreach (var installation in installations.Where(i => waiting.Contains(i.Id) && i.InstalledVersion is not null))
                {
                    if (!installation.IsEnabled)
                        await plugins.ExecuteCommandAsync(new EnableInstallationCommand(installation.Id));

                    foreach (var function in installation.Functions.Where(f => !f.IsEnabled))
                        await plugins.ExecuteCommandAsync(new EnableInstallationFunctionCommand(installation.Id, function.Name));

                    _seeded.Remove(installation.Id);
                    _logger.LogInformation("Seeded installation {PluginName} of client {ClientId} confirmed by the device and enabled",
                        installation.PluginName, clientId);
                }

                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxAttempts)
            {
                // the next attempt reads the installations again
            }
        }
    }
}
