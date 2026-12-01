using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Collections.CreateCollection;

public record CreateCollectionCommand(Guid CreatorId, string Name, string? Description, bool IsDefault = false) : ICommand<Guid>;
