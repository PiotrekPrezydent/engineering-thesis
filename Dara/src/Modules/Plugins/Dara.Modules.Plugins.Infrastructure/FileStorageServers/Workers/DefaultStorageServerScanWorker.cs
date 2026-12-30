using Dara.BuildingBlocks.Application.Outbound;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RequestStorageServerScan;
using Dara.Modules.Plugins.Application.Options;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Plugins.Infrastructure.FileStorageServers.Workers;

// brings the plugins that lie on the default file storage server into the module without anybody asking; the servers of
// accounts are never asked in the background
internal class DefaultStorageServerScanWorker : BackgroundService
{
    // shorter than the interval of the scans, because the last scan ends a moment after the check that queued it
    private static readonly TimeSpan MaxCheckInterval = TimeSpan.FromMinutes(1);

    private readonly IModuleCompositionRoot _compositionRoot;
    private readonly IOutboundAddressPolicy _outbound;
    private readonly PluginsOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DefaultStorageServerScanWorker> _logger;

    private bool _addressChecked;

    public DefaultStorageServerScanWorker(IModuleCompositionRoot compositionRoot, IOutboundAddressPolicy outbound, PluginsOptions options,
        TimeProvider timeProvider, ILogger<DefaultStorageServerScanWorker> logger)
    {
        _compositionRoot = compositionRoot;
        _outbound = outbound;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var checkInterval = _options.StorageServerScanInterval < MaxCheckInterval ? _options.StorageServerScanInterval : MaxCheckInterval;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await RequestScanAsync();
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogError(exception, "Error requesting the scan of the default file storage server");
                }

                await Task.Delay(checkInterval, _timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RequestScanAsync()
    {
        await using var scope = _compositionRoot.CreateAsyncScope();

        if (!_addressChecked)
        {
            WarnAboutAddress(await scope.ServiceProvider.GetRequiredService<IFileStorageServerRepository>().GetDefaultAsync());
            _addressChecked = true;
        }

        await scope.ServiceProvider.GetRequiredService<IPluginsModule>().ExecuteCommandAsync(new RequestStorageServerScanCommand(null));
    }

    // the seed writes the default server past the check of a registration, so the operator learns here what is missing
    private void WarnAboutAddress(FileStorageServer server)
    {
        var address = new Uri(server.Url);
        if (!_outbound.MayBeSaved(address))
        {
            _logger.LogWarning("DEFAULT FILE STORAGE SERVER AT {Host}:{Port} IS PRIVATE, ADD IT TO Modules:Plugins:Outbound:AllowedPrivateHosts",
                address.Host, address.Port);
        }
    }
}
