namespace Dara.Contracts.Identity.Requests;

public record ChangeAccountPasswordRequest(string CurrentPassword, string NewPassword);
