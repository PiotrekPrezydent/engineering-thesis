namespace Dara.Contracts.Identity.Responses;

public record AccountResponse(Guid UserId, string Login, string Email);
