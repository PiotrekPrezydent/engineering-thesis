using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;

namespace Dara.Clients.Cli.Startup;

// the sign-in at start: a code of the command line gives a new session (--login-code before --register-code), without a
// code or after one that failed the saved session goes on; a refusal or a server that is down only prints, the console
// still starts. A data folder in use by another client throws InstanceInUseException, that console cannot do anything
public sealed class StartupSignIn(DaraClient client, ConsoleOutput output, ProblemPrinter problems)
{
    // false when a sign-in was tried and failed; no saved session and no code is not a failure
    public async Task<bool> RunAsync(LaunchOptions launch, CancellationToken cancellationToken)
    {
        var byCode = launch.LoginCode is not null || launch.RegisterCode is not null;
        if (byCode && await TryAsync(() => SignInAsync(launch, cancellationToken), cancellationToken))
            return true;

        var resumed = await TryAsync(() => ResumeAsync(hint: !byCode, cancellationToken), cancellationToken);
        return resumed && !byCode;
    }

    private async Task<bool> SignInAsync(LaunchOptions launch, CancellationToken cancellationToken)
    {
        if (launch.LoginCode is null)
            return problems.PrintSignIn("Registration", await client.RegisterAsync(launch.RegisterCode!, cancellationToken));

        if (launch.RegisterCode is not null)
            output.Error("--login-code and --register-code together: only --login-code is used");

        return problems.PrintSignIn("Sign-in", await client.LoginAsync(launch.LoginCode, cancellationToken));
    }

    private async Task<bool> ResumeAsync(bool hint, CancellationToken cancellationToken)
    {
        if (await client.StartAsync(cancellationToken))
            output.Line($"Signed in from the saved session: account {client.UserId}, client {client.ClientId}");
        else if (hint)
            output.Line($"Sign in: {ProblemPrinter.SignInHint}");

        return true;
    }

    private async Task<bool> TryAsync(Func<Task<bool>> signIn, CancellationToken cancellationToken)
    {
        try
        {
            return await signIn();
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
