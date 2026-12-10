using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Plugins.Commands.ChangeDocumentation;

public class ChangeDocumentationCommandHandler : ICommandHandler<ChangeDocumentationCommand>
{
    private readonly IPluginRepository _plugins;

    public ChangeDocumentationCommandHandler(IPluginRepository plugins)
    {
        _plugins = plugins;
    }

    public async Task HandleAsync(ChangeDocumentationCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));

        plugin.ChangeDocumentation(command.Methods);
    }
}
