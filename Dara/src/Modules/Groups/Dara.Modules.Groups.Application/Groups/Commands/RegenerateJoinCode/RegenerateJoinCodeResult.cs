namespace Dara.Modules.Groups.Application.Groups.Commands.RegenerateJoinCode;

// the expiry in utc, null when the code does not expire
public record RegenerateJoinCodeResult(string JoinCode, DateTime? ExpiresAt);
