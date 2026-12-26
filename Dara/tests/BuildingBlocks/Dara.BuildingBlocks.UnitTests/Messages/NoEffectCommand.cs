using Dara.BuildingBlocks.Application.Commands;

namespace Dara.BuildingBlocks.UnitTests.Messages;

// its handler finds nothing to change and saves nothing
public record NoEffectCommand(string Name) : ICommand;
