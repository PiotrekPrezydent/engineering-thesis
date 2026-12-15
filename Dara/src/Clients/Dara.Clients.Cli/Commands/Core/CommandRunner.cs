using System.Text.Json;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Api.Http;

namespace Dara.Clients.Cli.Commands.Core;

// the one place where commands run: a command that needs a session waits for a sign-in, a refused request shows its
// problem, a failure of the network or of a file is one line, and the console goes on with the next command. The SDK
// already retries what is worth retrying, so nothing is retried here
public sealed class CommandRunner(DaraClient client, ConsoleOutput output, ProblemPrinter problems)
{
    public async Task RunAsync(ConsoleCommand command, CommandArguments arguments, CancellationToken cancellationToken)
    {
        if (command.RequiresSession && !client.IsSignedIn)
        {
            output.Error($"sign in first: {ProblemPrinter.SignInHint}");
            return;
        }

        try
        {
            await command.RunAsync(arguments, cancellationToken);
        }
        catch (CommandUsageException e)
        {
            output.Error($"{e.Message}; usage: {command.Usage}");
        }
        catch (DaraApiException e)
        {
            problems.Print(e);
        }
        catch (OperationCanceledException)
        {
            output.Error(cancellationToken.IsCancellationRequested ? "cancelled" : "the server did not answer in time");
        }
        catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException or JsonException)
        {
            output.Error($"error: {e.Message}");
        }
    }
}
