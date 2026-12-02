namespace Dara.Clients.Cli.Common.CLI;

public class CLICommand : Attribute
{
    public string[] CommandNames;
    
    public CLICommand(params string[] commandNames)
    {
        CommandNames = commandNames;
    }
}