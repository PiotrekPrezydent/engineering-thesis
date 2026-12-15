namespace Dara.Clients.Cli.Commands.Core;

// the commands of one area (one file in Commands/), registered by Program
public interface ICommandSet
{
    IEnumerable<ConsoleCommand> Commands { get; }
}
