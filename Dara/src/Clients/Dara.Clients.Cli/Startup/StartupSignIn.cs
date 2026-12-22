using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;

namespace Dara.Clients.Cli.Startup;

// the sign-in at start: a code of the command line replaces any saved session (--login-code before --register-code),
// otherwise the saved session goes on; a refusal or a server that is down only prints, the console still starts. A data
// folder in use by another client throws InstanceInUseException, that console cannot do anything
public sealed class StartupSignIn(DaraClient client, ConsoleOutput output, ProblemPrinter problems)
{
    // false when a sign-in was tried and failed; no saved session and no code is not a failure
    public async Task<bool> RunAsync(LaunchOptions launch, CancellationToken cancellationToken)
    {
        try
        {
            if (launch.LoginCode is not null)
            {
                if (launch.RegisterCode is not null)
                    output.Error("--login-code and --register-code together: only --login-code is used");

                return problems.PrintSignIn("Sign-in", await client.LoginAsync(launch.LoginCode, cancellationToken));
            }

            if (launch.RegisterCode is not null)
                return problems.PrintSignIn("Registration", await client.RegisterAsync(launch.RegisterCode, cancellationToken));

            output.Line(await client.StartAsync(cancellationToken)
                ? $"Signed in from the saved session: account {client.UserId}, client {client.ClientId}"
                : $"Sign in: {ProblemPrinter.SignInHint}");
            return true;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException
                                      || e is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            output.Error($"Could not sign in: {e.Message}");
            output.Line($"Sign in later: {ProblemPrinter.SignInHint}");
            return false;
        }
    }
}
