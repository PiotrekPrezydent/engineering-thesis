using System.Text;

namespace Dara.MigrationService.Accounts;

// the password of a new account: typed twice without showing it, or the first line of a redirected input
public static class PasswordInput
{
    // null with a problem to print when no password was given or the second one differs
    public static async Task<(string? Password, string? Problem)> ReadAsync(CancellationToken cancellationToken)
    {
        if (Console.IsInputRedirected)
        {
            using var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
            var line = await input.ReadLineAsync(cancellationToken);
            return string.IsNullOrEmpty(line) ? (null, "The input has no password in its first line") : (line, null);
        }

        var password = await ReadHiddenAsync("Password: ", cancellationToken);
        var repeated = await ReadHiddenAsync("Password again: ", cancellationToken);
        return password == repeated ? (password, null) : (null, "The passwords differ");
    }

    private static async Task<string> ReadHiddenAsync(string label, CancellationToken cancellationToken)
    {
        Console.Write(label);
        try
        {
            var typed = new StringBuilder();
            while (true)
            {
                // ReadKey alone would not notice Ctrl+C
                while (!Console.KeyAvailable)
                    await Task.Delay(30, cancellationToken);

                var key = Console.ReadKey(intercept: true);
                if (key.Key == ConsoleKey.Enter)
                    return typed.ToString();

                if (key.Key == ConsoleKey.Backspace)
                    typed.Length = Math.Max(0, typed.Length - 1);
                else if (!char.IsControl(key.KeyChar))
                    typed.Append(key.KeyChar);
            }
        }
        finally
        {
            Console.WriteLine();
        }
    }
}
