using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Plugins.Commands.ChangeDocumentation;

internal class ChangeDocumentationCommandHandler : ICommandHandler<ChangeDocumentationCommand>
{
    private readonly IPluginRepository _plugins;
    private readonly TimeProvider _timeProvider;

    public ChangeDocumentationCommandHandler(IPluginRepository plugins, TimeProvider timeProvider)
    {
        _plugins = plugins;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(ChangeDocumentationCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));

        plugin.ChangeDocumentation(command.Methods.ToDocumentation(), _timeProvider.GetUtcNow().UtcDateTime);
    }
}
