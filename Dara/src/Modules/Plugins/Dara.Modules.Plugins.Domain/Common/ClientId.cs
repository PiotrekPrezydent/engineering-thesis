using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.Common;

// a client device of identity, kept as the module's own id
public record ClientId(Guid Value) : BaseEntityId(Value);
