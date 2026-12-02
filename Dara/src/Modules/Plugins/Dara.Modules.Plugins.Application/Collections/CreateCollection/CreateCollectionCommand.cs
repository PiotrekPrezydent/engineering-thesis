using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Collections.CreateCollection;

public record CreateCollectionCommand(Guid CreatorId, string Name, string? Description, bool IsDefault = false) : ICommand<Guid>;
