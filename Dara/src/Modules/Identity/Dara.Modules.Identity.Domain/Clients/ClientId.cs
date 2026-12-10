namespace Dara.Modules.Identity.Domain.Clients;

// given by the server when a client is created, global and never changed; Groups knows the client as a member and
// Plugins as a subscriber by the same id, Authorization as a subject
public record ClientId(Guid Value) : BaseEntityId(Value);
