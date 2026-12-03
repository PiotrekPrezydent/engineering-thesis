using System.Diagnostics;
using Dara.DevTools.Interaction;
using Dara.DevTools.Processes;
using Dara.DevTools.Server;

namespace Dara.DevTools.Clients;

// a console client run from its build in artifacts/ with an instance of its own (dt-<name>), signed in with a fresh
// code of the panel on every start. A client of the tool is always temporary: after it ends, the folder of its
// instance (state.json, plugins/) is removed
public sealed class ClientTarget : IDevTarget
{
    public const string InstancePrefix = "dt-";

    private readonly DevPaths _paths;
    private readonly Prompt _prompt;
    private readonly string _account;
    private Guid? _clientId;
    private string? _serverName;
    private HashSet<Guid>? _clientsBeforeRegistration;

    // serverName is the name of an existing client of the account; null registers a new client
    public ClientTarget(DevPaths paths, Prompt prompt, string account, string instance, string? serverName)
    {
        _paths = paths;
        _prompt = prompt;
        _account = account;
        _serverName = serverName;
        Instance = InstanceName(instance);
    }

    public string Instance { get; }
    public string Name => $"client {Instance}";
    public string DataFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dara", Instance);

    // dt- and the letters, digits, - and _ of the name, at most 64 characters (DaraClientOptions.IsValidInstanceName)
    public static string InstanceName(string name)
    {
        var plain = new string(name.Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').ToArray());
        if (plain.Length == 0)
            plain = "client";

        return InstancePrefix + plain[..Math.Min(plain.Length, 64 - InstancePrefix.Length)];
    }

    public async Task<ProcessStartInfo?> PrepareAsync()
    {
        if (!File.Exists(_paths.ClientExe))
        {
            _prompt.Say("the client is not built yet, building it");
            if (!await ConsoleCommand.BuildAsync(_paths.ClientProject))
                return null;
        }

        var password = EnvFile.Read(_paths.EnvFile)?.GetValueOrDefault("Seed__UserPassword");
        if (string.IsNullOrEmpty(password))
        {
            _prompt.Say($"no Seed__UserPassword in .env: {EnvironmentCheck.SetupFix}");
            return null;
        }

        var code = await CodeAsync(password);
        if (code is null)
            return null;

        var info = new ProcessStartInfo(_paths.ClientExe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(_paths.ClientExe) };
        foreach (var argument in new[] { "--instance", Instance, "--server", DevPaths.ServerUrl.ToString(), code.Value.Argument, code.Value.Code })
            info.ArgumentList.Add(argument);

        return info;
    }

    public void CleanUp()
    {
        // the files of the instance may stay locked for a moment after the exit
        for (var attempt = 0; Directory.Exists(DataFolder); attempt++)
        {
            try
            {
                Directory.Delete(DataFolder, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (attempt == 10)
                {
                    _prompt.Say($"could not remove {DataFolder}: {e.Message}");
                    return;
                }

                Thread.Sleep(200);
            }
        }
    }

    // a login code for a client the server knows; a registration code otherwise, and the new client is found by the
    // next start (a reload)
    private async Task<(string Argument, string Code)?> CodeAsync(string password)
    {
        using var panel = new PanelApi(DevPaths.ServerUrl);
        try
        {
            if (!await panel.SignInAsync(_account, password))
            {
                _prompt.Say($"the account {_account} was refused; the server may run with an older .env");
                return null;
            }

            var clients = await panel.GetClientsAsync();
            if (_clientsBeforeRegistration is not null)
            {
                var registered = clients.Where(c => !_clientsBeforeRegistration.Contains(c.ClientId)).ToList();
                if (registered.Count == 1)
                    (_clientId, _serverName) = (registered[0].ClientId, registered[0].Name);

                _clientsBeforeRegistration = null;
            }

            // by id, else by name: a restarted server seeds its clients again with new ids
            var known = clients.FirstOrDefault(c => !c.IsRevoked && c.ClientId == _clientId)
                ?? clients.FirstOrDefault(c => !c.IsRevoked && c.Name == _serverName);
            if (known is not null)
            {
                _clientId = known.ClientId;
                return ("--login-code", await panel.LoginCodeAsync(known.ClientId));
            }

            if (_serverName is not null)
                _prompt.Say($"no client {_serverName} on the server any more, registering a new one");

            _clientsBeforeRegistration = clients.Select(c => c.ClientId).ToHashSet();
            return ("--register-code", await panel.RegistrationCodeAsync());
        }
        catch (HttpRequestException)
        {
            _prompt.Say($"the server does not answer at {DevPaths.ServerUrl}; start it first (start-server)");
            return null;
        }
        catch (InvalidOperationException e)
        {
            _prompt.Say(e.Message);
            return null;
        }
    }
}
