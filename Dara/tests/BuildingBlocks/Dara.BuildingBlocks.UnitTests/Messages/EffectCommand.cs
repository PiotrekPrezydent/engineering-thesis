using Dara.BuildingBlocks.Application.Commands;

namespace Dara.BuildingBlocks.UnitTests.Messages;

public record EffectCommand(string Name) : ICommand;
