namespace Dara.MigrationService.Accounts;

// the account of --add-user; its password is never an argument, the history of the shell and the list of processes would
// keep it
public sealed record NewAccount(string Login, string Email);
