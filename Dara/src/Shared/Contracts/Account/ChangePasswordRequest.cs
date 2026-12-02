namespace Dara.Shared.Contracts.Account;

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
