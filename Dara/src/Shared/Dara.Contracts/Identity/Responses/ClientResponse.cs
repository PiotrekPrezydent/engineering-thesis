namespace Dara.Contracts.Identity.Responses;

// Kind is one of ClientKinds, ClientDeviceType is Pc, Phone, Tablet, Watch or Other; IsConnected says whether the client has
// a connection to the hub now
public record ClientResponse(
    Guid ClientId,
    Guid UserId,
    string Kind,
    bool IsMain,
    string Name,
    string ClientDeviceType,
    bool IsRevoked,
    DateTime RegisteredAt,
    DateTime? RevokedAt,
    bool IsConnected);
