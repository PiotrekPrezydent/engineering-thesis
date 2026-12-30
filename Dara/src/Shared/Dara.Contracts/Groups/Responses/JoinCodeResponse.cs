namespace Dara.Contracts.Groups.Responses;

// without a date the code does not expire
public record JoinCodeResponse(string JoinCode, DateTime? ExpiresAt);
