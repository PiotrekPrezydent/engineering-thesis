using Dara.Contracts.Identity.Responses;

namespace Dara.Clients.Cli.Output;

// the account, its clients, the accounts this client sees (the source of ids for as) and a registration or login code,
// which the server shows only once
public sealed class IdentityPrinter(ConsoleOutput output)
{
    public void PrintAccount(AccountResponse account)
    {
        output.Lines([$"account {account.UserId}", $"  login {account.Login}", $"  e-mail {account.Email}"]);
    }

    public void PrintClients(IReadOnlyList<ClientResponse> clients)
    {
        output.Table("no clients", ["client", "name", "kind", "device", "state", "registered"], clients.Select(c =>
            (IReadOnlyList<string?>)[c.ClientId.ToString(), c.Name, c.Kind, c.ClientDeviceType, State(c), ConsoleOutput.Time(c.RegisteredAt)]));
    }

    public void PrintClient(ClientResponse client)
    {
        var lines = new List<string>
        {
            $"client {client.ClientId}",
            $"  name {client.Name}",
            $"  kind {client.Kind}, device {client.ClientDeviceType}{(client.IsMain ? ", the main client of the account" : "")}",
            $"  account {client.UserId}",
            $"  registered {ConsoleOutput.Time(client.RegisteredAt)}",
            $"  {State(client)}"
        };
        if (client.RevokedAt is { } revokedAt)
            lines.Add($"  revoked {ConsoleOutput.Time(revokedAt)}");

        output.Lines(lines);
    }

    public void PrintUsers(IReadOnlyList<UserSummaryResponse> users)
    {
        output.Table("no accounts", ["account", "login"], users.Select(u => (IReadOnlyList<string?>)[u.UserId.ToString(), u.Login]));
    }

    public void PrintUser(UserResponse user)
    {
        output.Lines([$"account {user.UserId}", $"  login {user.Login}", $"  main client {user.MainClientId}"]);
        PrintClients(user.Clients);
    }

    // "registration" or "login"
    public void PrintCode(string what, ClientCodeResponse code)
    {
        output.Lines(
        [
            $"{what} code {code.Code}",
            $"  valid until {ConsoleOutput.Time(code.ExpiresAt)}; it is shown only this once"
        ]);
    }

    private static string State(ClientResponse client)
    {
        return client.IsRevoked ? "revoked" : client.IsConnected ? "connected" : "not connected";
    }
}
