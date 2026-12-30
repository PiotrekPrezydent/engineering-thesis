namespace Dara.Clients.Cli.Shell;

// how the console ended, for the script that started it
public static class ExitCodes
{
    public const int Done = 0;
    // a command or a sign-in failed, only with redirected input
    public const int Failed = 1;
    // the command line of the console is wrong, nothing started
    public const int WrongArguments = 2;
    // another client works in the data folder of the instance, nothing started
    public const int InstanceInUse = 3;
}
