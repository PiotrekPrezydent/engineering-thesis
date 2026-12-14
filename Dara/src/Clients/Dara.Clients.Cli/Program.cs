using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Cli.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace Dara.Clients.Cli;

// --instance <name> picks the folder of the client (%LOCALAPPDATA%/Dara/<name>, "default" without it), so two clients
// run on one computer; --server <url> another server than http://127.0.0.1:5273; --login-code <code> or
// --register-code <code> sign in at start with that code (the saved session is replaced); --name <name> the name a new
// client registers with (the server picks one without it)
class Program
{
    static async Task Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);

        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(options =>
        {
            options.FormatterName = nameof(SharedLogFormatter);
        });
        builder.Logging.AddConsoleFormatter<SharedLogFormatter, ConsoleFormatterOptions>();

        var instance = builder.Configuration.GetValue<string>("instance") ?? DaraClientOptions.DefaultInstance;
        if (!DaraClientOptions.IsValidInstanceName(instance))
        {
            Console.WriteLine("--instance takes 1 to 64 letters, digits, - or _");
            return;
        }

        var server = builder.Configuration.GetValue<string>("server");
        var name = builder.Configuration.GetValue<string>("name");
        var options = DaraClientOptions.ForInstance(instance, server is null ? null : new Uri(server)) with
        {
            Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim()
        };
        builder.Services.AddSingleton(options);
        builder.Services.AddTransient<CLIClient>();

        var host = builder.Build();
        await host.Services.GetRequiredService<CLIClient>().RunAsync();
    }
}
