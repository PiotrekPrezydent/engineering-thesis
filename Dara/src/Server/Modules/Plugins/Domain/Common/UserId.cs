using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Common;

// an account of identity, kept as the module's own id
public record UserId(Guid Value) : BaseEntityId(Value);
