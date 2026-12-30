namespace Dara.Contracts.Identity.Responses;

// an account as others see it, so without the e-mail
public record UserResponse(Guid UserId, string Login, Guid MainClientId, IReadOnlyList<ClientResponse> Clients);
