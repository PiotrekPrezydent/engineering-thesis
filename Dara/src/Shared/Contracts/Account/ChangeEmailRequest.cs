namespace Dara.Shared.Contracts.Account;

public record ChangeEmailRequest(string CurrentPassword, string NewEmail);
