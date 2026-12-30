using Dara.BuildingBlocks.Application.Commands;

namespace Dara.BuildingBlocks.UnitTests.Messages;

// a command with a result cannot be queued
public record CommandWithResult(string Name) : ICommand<int>;
