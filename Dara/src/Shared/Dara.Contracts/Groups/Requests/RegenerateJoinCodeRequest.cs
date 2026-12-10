namespace Dara.Contracts.Groups.Requests;

// the new code replaces the old one at once, without a date it does not expire
public record RegenerateJoinCodeRequest(DateTime? ExpiresAt);
