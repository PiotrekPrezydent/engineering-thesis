using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.Clients.InternalCommands.RemoveExpiredClientCodes;
using Dara.Modules.Identity.Application.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Identity.Infrastructure.Codes;

// removes the codes nobody used in time, right after the start and then every ExpiredClientCodesInterval; a failed round is
// logged and the next one tries again
internal class ExpiredClientCodesWorker : BackgroundService
{
    private readonly IModuleCompositionRoot _compositionRoot;
    private readonly IdentityOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ExpiredClientCodesWorker> _logger;

    public ExpiredClientCodesWorker(IModuleCompositionRoot compositionRoot, IdentityOptions options, TimeProvider timeProvider,
        ILogger<ExpiredClientCodesWorker> logger)
    {
        _compositionRoot = compositionRoot;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_options.ExpiredClientCodesInterval, _timeProvider);
        try
        {
            do
            {
                try
                {
                    await using var scope = _compositionRoot.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<IIdentityModule>().ExecuteCommandAsync(new RemoveExpiredClientCodesCommand());
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogError(exception, "Error removing the expired client codes");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
