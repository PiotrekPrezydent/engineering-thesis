using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;

namespace Dara.Clients.Cli.Startup;

// the sign-in at start: a code of the command line replaces any saved session (--login-code before --register-code),
// otherwise the saved session goes on; a refusal or a server that is down only prints, the console still starts
public sealed class StartupSignIn(DaraClient client, ConsoleOutput output, ProblemPrinter problems)
{
    public async Task RunAsync(LaunchOptions launch, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(client.Options.DataFolder);
        try
        {
            if (launch.LoginCode is not null)
            {
                if (launch.RegisterCode is not null)
                    output.Error("--login-code and --register-code together: only --login-code is used");

                problems.PrintSignIn("Sign-in", await client.LoginAsync(launch.LoginCode, cancellationToken));
            }
            else if (launch.RegisterCode is not null)
            {
                problems.PrintSignIn("Registration", await client.RegisterAsync(launch.RegisterCode, cancellationToken));
            }
            else if (await client.StartAsync(cancellationToken))
            {
                output.Line($"Signed in from the saved session: account {client.UserId}, client {client.ClientId}");
            }
            else
            {
                output.Line($"Sign in: {ProblemPrinter.SignInHint}");
            }
        }
        catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException
                                      || e is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            output.Error($"Could not sign in: {e.Message}");
            output.Line($"Sign in later: {ProblemPrinter.SignInHint}");
        }
    }
}
