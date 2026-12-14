using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Session;
using Dara.Clients.Cli.Common.CLI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Cli;

// the console of one client instance: the commands go to Dara.Clients.Sdk, its events are printed at once
public class CLIClient
{
    private readonly DaraClientOptions _options;
    private readonly ILoggerFactory _loggers;
    private readonly string? _loginCode;
    private readonly string? _registerCode;

    public CLIClient(DaraClientOptions options, ILoggerFactory loggers, IConfiguration configuration)
    {
        _options = options;
        _loggers = loggers;
        _loginCode = configuration.GetValue<string>("login-code");
        _registerCode = configuration.GetValue<string>("register-code");
    }

    public async Task RunAsync()
    {
        await using var client = new DaraClient(_options, _loggers);
        client.EventRaised += ConsoleEvents.Print;

        var interpreter = new CLILineInterpreter();
        interpreter.BindObjectCommands(new ClientCommands(client));
        interpreter.BindObjectCommands(new ApiCommands(client));

        Console.WriteLine($"Dara client, data in {_options.DataFolder}, server {_options.ServerUrl}");
        if (_loginCode is not null || _registerCode is not null)
        {
            // a code of the command line replaces any saved session
            if (_loginCode is not null && _registerCode is not null)
                Console.WriteLine("--login-code and --register-code together: only --login-code is used");

            Directory.CreateDirectory(_options.DataFolder);
            var result = _loginCode is not null
                ? await client.LoginAsync(_loginCode)
                : await client.RegisterAsync(_registerCode!);
            var what = _loginCode is not null ? "Sign-in" : "Registration";
            Console.WriteLine(result.Succeeded
                ? $"Signed in, user id {result.UserId}, client id {result.ClientId}"
                : $"{what} refused: {result.Error}");
            if (!result.Succeeded)
                Console.WriteLine("Sign in: register <code> for a new client or login <code> (the code comes from the account panel)");
        }
        else if (await client.StartAsync())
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
