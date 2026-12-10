using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Modules.Plugins.Domain.Common;

namespace Dara.Modules.Plugins.Application.Cascades.CreateClientPluginRegistry;

public class CreateClientPluginRegistryCommandHandler : ICommandHandler<CreateClientPluginRegistryCommand>
{
    private readonly IClientPluginRegistryRepository _registries;

    public CreateClientPluginRegistryCommandHandler(IClientPluginRegistryRepository registries)
    {
        _registries = registries;
    }

    public async Task HandleAsync(CreateClientPluginRegistryCommand command)
    {
        var clientId = new ClientId(command.ClientId);
        if (await _registries.FindByIdAsync(clientId) is not null)
        {
            return;
        }

        await _registries.AddAsync(ClientPluginRegistry.Create(clientId, new UserId(command.OwnerId)));
    }
}
