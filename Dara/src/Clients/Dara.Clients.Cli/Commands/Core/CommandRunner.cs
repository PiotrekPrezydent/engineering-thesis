using System.Text.Json;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Api.Http;

namespace Dara.Clients.Cli.Commands.Core;

// the one place where commands run: a command that needs a session waits for a sign-in, a refused request shows its
// problem, any other failure is one line, and the console goes on with the next command: it also hosts the plugins, so no
// command may end it. The SDK already retries what is worth retrying, so nothing is retried here
public sealed class CommandRunner(DaraClient client, ConsoleOutput output, ProblemPrinter problems)
{
    // false when the command did not do what it says; the reason is on the console by then
    public async Task<bool> RunAsync(ConsoleCommand command, CommandArguments arguments, CancellationToken cancellationToken)
    {
        if (command.RequiresSession && !client.IsSignedIn)
        {
            output.Error($"sign in first: {ProblemPrinter.SignInHint}");
            return false;
        }

        try
        {
            await command.RunAsync(arguments, cancellationToken);
            return true;
        }
        catch (CommandFailedException)
        {
            // the command said why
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
        catch (Exception e)
        {
            // an answer or a state the command does not expect; the kind of the exception helps to find it
            output.Error($"error: {e.GetType().Name}: {e.Message}");
        }

        return false;
    }
}
