namespace Dara.Contracts.Identity.Requests;

public record ChangeAccountEmailRequest(string CurrentPassword, string NewEmail);
