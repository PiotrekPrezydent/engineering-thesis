namespace Dara.Contracts.Account;

public record ChangeEmailRequest(string CurrentPassword, string NewEmail);
