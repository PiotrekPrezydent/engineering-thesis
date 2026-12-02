using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.Common;

// an account of identity, kept as the module's own id
public record UserId(Guid Value) : BaseEntityId(Value);
