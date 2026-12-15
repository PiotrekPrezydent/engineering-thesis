using System.Text;
using Dara.Clients.Cli.Output;

namespace Dara.Clients.Cli.Input;

// questions asked while a command runs: a secret (a password, the AuthConfig of a server) is read without showing it, so
// it never gets into the command line, the history of the window or a log; a destructive command asks y/N. With
// redirected input the secret is the next line and a destructive command needs --yes
public sealed class ConsolePrompt(ConsoleOutput output)
{
    public async Task<string> ReadSecretAsync(string label, CancellationToken cancellationToken)
    {
        output.ShowPrompt($"{label}: ");
        try
        {
            if (Console.IsInputRedirected)
                return await ReadLineAsync(cancellationToken) ?? throw new CommandUsageException($"the input ended before the {label}");

            var secret = new StringBuilder();
            while (true)
            {
                while (!Console.KeyAvailable)
                    await Task.Delay(30, cancellationToken);

                var key = Console.ReadKey(intercept: true);
                if (key.Key == ConsoleKey.Enter)
                    return secret.ToString();

                if (key.Key == ConsoleKey.Backspace)
                {
                    if (secret.Length > 0)
                        secret.Length--;
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    secret.Append(key.KeyChar);
                }
            }
        }
        finally
        {
            output.EndPrompt(notEchoed: "");
        }
    }

    // true only for y or yes; --yes of the command answers it at once
    public async Task<bool> ConfirmAsync(string question, bool yes, CancellationToken cancellationToken)
    {
        if (yes)
            return true;

        if (Console.IsInputRedirected)
        {
            output.Error($"{question}: add --yes, the input is redirected");
            return false;
        }

        output.ShowPrompt($"{question} [y/N] ");
        string? answer;
        try
        {
            answer = await ReadLineAsync(cancellationToken);
        }
        finally
        {
            output.EndPrompt();
        }

        var confirmed = answer?.Trim().ToLowerInvariant() is "y" or "yes";
        if (!confirmed)
            output.Line("not done");

        return confirmed;
    }

    // Console.ReadLine blocks its thread, so it waits on another one and the command can still be cancelled
    private static Task<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        return Task.Run(Console.ReadLine, CancellationToken.None).WaitAsync(cancellationToken);
    }
}
