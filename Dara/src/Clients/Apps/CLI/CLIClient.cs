using Dara.Clients.Core;
using Dara.Shared.Common.CLI;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Apps.CLI;

// the console of one client instance: the commands go to Dara.Clients.Core, its events are printed at once
public class CLIClient
{
    private readonly DaraClientOptions _options;
    private readonly ILoggerFactory _loggers;

    public CLIClient(DaraClientOptions options, ILoggerFactory loggers)
    {
        _options = options;
        _loggers = loggers;
    }

    public async Task RunAsync()
    {
        await using var client = new DaraClient(_options, _loggers);
        client.EventRaised += ConsoleEvents.Print;

        var interpreter = new CLILineInterpreter();
        interpreter.BindObjectCommands(new ClientCommands(client));
        interpreter.BindObjectCommands(new ApiCommands(client));

        Console.WriteLine($"Dara client, data in {_options.DataFolder}, server {_options.ServerUrl}");
        if (await client.StartAsync())
            Console.WriteLine($"Signed in from the saved session, client id {client.ClientId}");
        else
            Console.WriteLine("Sign in: register <code> for a new client or login <code> (the code comes from the account panel)");

        while (true)
        {
            Console.Write("Type command: ");
            var read = Console.ReadLine();
            if (read is null)
                return;

            // Windows PowerShell 5.1 puts a BOM before the input it pipes to a process
            read = read.TrimStart('﻿');
            if (string.IsNullOrWhiteSpace(read))
                continue;

            await interpreter.HandleAsync(read);
        }
    }
}
