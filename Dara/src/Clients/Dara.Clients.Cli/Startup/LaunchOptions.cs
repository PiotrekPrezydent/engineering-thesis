using System.Diagnostics.CodeAnalysis;
using Dara.Clients.Sdk.Configuration;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Cli.Startup;

// the arguments of the command line, as --key value or --key=value:
//   --instance <name>          the folder of the client (%LOCALAPPDATA%/Dara/<name>, "default" without it), so two
//                              clients run on one computer
//   --server <url>             another server than http://127.0.0.1:5273; https, or http on this computer
//   --allow-http               accepts http to another computer: the tokens and the plugins go as plain text (a closed
//                              test network)
//   --login-code <code>        sign in at start with a login code (the saved session is replaced); - reads it from stdin
//   --register-code <code>     register a new client at start with a registration code; - reads it from stdin
//   --name <name>              the name a new client registers with (the server picks one without it)
//   --isolated-console         every plugin installation in a process with its own console (the default on Windows)
//   --no-isolated-console      the plugins in this process, they write to this console (the default elsewhere)
//   --log-level <level>        Trace, Debug, Information, Warning (the default), Error, Critical or None
//   --verbose                  the level Debug
public sealed record LaunchOptions(
    string Instance,
    Uri? ServerUrl,
    bool AllowHttp,
    string? LoginCode,
    string? RegisterCode,
    string? Name,
    PluginExecutionMode PluginExecution,
    LogLevel LogLevel)
{
    private const string Isolated = "--isolated-console";
    private const string NotIsolated = "--no-isolated-console";
    private const string Verbose = "--verbose";
    private const string AllowHttpKey = "--allow-http";
    private const string InstanceKey = "--instance";
    private const string Server = "--server";
    private const string LoginCodeKey = "--login-code";
    private const string RegisterCodeKey = "--register-code";
    private const string NameKey = "--name";
    private const string LogLevelKey = "--log-level";

    private static readonly string[] Switches = [Isolated, NotIsolated, Verbose, AllowHttpKey];
    private static readonly string[] Valued = [InstanceKey, Server, LoginCodeKey, RegisterCodeKey, NameKey, LogLevelKey];

    // a code given as - comes as the next line of stdin, so it does not show in the list of processes
    public static bool TryParse(IReadOnlyList<string> args, TextReader stdin, [NotNullWhen(true)] out LaunchOptions? options,
        [NotNullWhen(false)] out string? error)
    {
        options = null;
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var switches = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Count; i++)
        {
            var key = args[i];
            string? value = null;
            var equals = key.IndexOf('=');
            if (key.StartsWith("--", StringComparison.Ordinal) && equals > 2)
            {
                value = key[(equals + 1)..];
                key = key[..equals];
            }

            if (Switches.Contains(key))
            {
                if (value != null)
                    return Fail($"{key} takes no value", out error);

                switches.Add(key);
            }
            else if (Valued.Contains(key))
            {
                if (value == null)
                {
                    if (i + 1 >= args.Count)
                        return Fail($"{key} needs a value", out error);

                    value = args[++i];
                }

                values[key] = value;
            }
            else
            {
                return Fail($"unknown argument {args[i]}; known: {string.Join(", ", Valued.Concat(Switches))}", out error);
            }
        }

        var instance = values.GetValueOrDefault(InstanceKey, DaraClientOptions.DefaultInstance);
        if (!DaraClientOptions.IsValidInstanceName(instance))
            return Fail($"{InstanceKey} takes 1 to 64 letters, digits, - or _", out error);

        Uri? server = null;
        if (values.TryGetValue(Server, out var serverText)
            && (!Uri.TryCreate(serverText, UriKind.Absolute, out server) || server.Scheme is not ("http" or "https")))
            return Fail($"{Server} takes an http or https address, e.g. http://127.0.0.1:5273", out error);

        var allowHttp = switches.Contains(AllowHttpKey);
        if (server != null && !allowHttp && !DaraClientOptions.IsSecure(server))
            return Fail($"{server} sends the tokens and the plugins as plain text: use https, or accept it with {AllowHttpKey}", out error);

        if (switches.Contains(Isolated) && switches.Contains(NotIsolated))
            return Fail($"{Isolated} and {NotIsolated} exclude each other", out error);

        var execution = switches.Contains(Isolated) ? PluginExecutionMode.IsolatedConsole
            : switches.Contains(NotIsolated) ? PluginExecutionMode.InProcess
            : OperatingSystem.IsWindows() ? PluginExecutionMode.IsolatedConsole : PluginExecutionMode.InProcess;

        var level = switches.Contains(Verbose) ? LogLevel.Debug : LogLevel.Warning;
        if (values.TryGetValue(LogLevelKey, out var levelText)
            && (!Enum.TryParse(levelText, ignoreCase: true, out level) || !Enum.IsDefined(level) || int.TryParse(levelText, out _)))
            return Fail($"{LogLevelKey} takes Trace, Debug, Information, Warning, Error, Critical or None", out error);

        if (!TryReadCode(values, LoginCodeKey, stdin, out var loginCode, out error)
            || !TryReadCode(values, RegisterCodeKey, stdin, out var registerCode, out error))
            return false;

        var name = values.GetValueOrDefault(NameKey)?.Trim();
        options = new LaunchOptions(instance, server, allowHttp, loginCode, registerCode, string.IsNullOrEmpty(name) ? null : name,
            execution, level);
        return true;
    }

    private static bool TryReadCode(Dictionary<string, string> values, string key, TextReader stdin, out string? code,
        [NotNullWhen(false)] out string? error)
    {
        error = null;
        code = values.GetValueOrDefault(key)?.Trim();
        if (code == "-")
        {
            // Windows PowerShell 5.1 puts a BOM before the input it pipes to a process
            code = stdin.ReadLine()?.TrimStart('﻿').Trim();
            if (string.IsNullOrEmpty(code))
                error = $"{key} -: no code on the standard input";
        }
        else if (code is { Length: 0 })
        {
            error = $"{key} needs a value";
        }

        return error is null;
    }

    private static bool Fail(string message, out string error)
    {
        error = message;
        return false;
    }
}
