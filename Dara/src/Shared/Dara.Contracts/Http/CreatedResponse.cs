namespace Dara.Contracts.Http;

// the id of what a request created, its address is in the Location header
public record CreatedResponse(Guid Id);
