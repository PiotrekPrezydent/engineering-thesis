using Dara.BuildingBlocks.Application.Authorization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Authorization.Application.Definitions.SynchronizeDefinitions;

// sent once at start-up, after every module is initialized, with the checked definitions of all modules; the only way
// permissions and roles change
public record SynchronizeDefinitionsCommand(IReadOnlyList<IModuleAuthorizationDefinition> Definitions) : ICommand;
