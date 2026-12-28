using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Plugins.Runtime;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Types;

namespace Dara.Clients.Cli.Output;

// file servers with their scans, plugins with their releases and documentation, installations with their settings, the manifest of this
// client and the local view of its plugins (state, where they run, error)
public sealed class PluginPrinter(ConsoleOutput output)
{
    public void PrintServers(IReadOnlyList<StorageServerResponse> servers)
    {
        output.Table("no file servers", ["server", "name", "type", "url", "plugins", "auth"], servers.Select(s =>
            (IReadOnlyList<string?>)[s.Id.ToString(), s.IsDefault ? $"{s.Name} (default)" : s.Name, s.ServerTypeName, s.Url,
                s.LivePluginCount.ToString(), s.HasAuthConfig ? "set" : "none"]));
    }

    public void PrintServer(StorageServerResponse server)
    {
        output.Lines(
        [
            $"file server {server.Id}{(server.IsDefault ? ", the default one" : "")}",
            $"  name {server.Name}",
            $"  type {server.ServerTypeName}, url {server.Url}",
            $"  owner {server.OwnerId}",
            $"  plugins {server.LivePluginCount}, auth config {(server.HasAuthConfig ? "set" : "none")}"
        ]);
    }

    public void PrintScan(StorageServerScanResponse scan)
    {
        if (scan.StartedAt is not { } startedAt)
        {
            output.Line("there is no scan result yet");
            return;
        }

        var lines = new List<string>
        {
            scan.EndedAt is { } endedAt
                ? $"the last scan {(scan.FailureReason is null ? "ended" : "failed")} {ConsoleOutput.Time(endedAt)}"
                : $"a scan runs since {ConsoleOutput.Time(startedAt)}"
        };
        if (scan.FailureReason != null)
            lines.Add($"  reason {scan.FailureReason}");

        lines.Add($"  plugins added {scan.AddedPluginCount}, new releases {scan.UpdatedPluginCount}, files left {scan.WaitingFileCount}");
        if (scan.RefusedFiles.Count > 0)
            lines.Add("  files that cannot be plugins, skipped until they change:");
        lines.AddRange(scan.RefusedFiles.Select(f => $"    {f.FileKey}: {f.Reason}"));
        output.Lines(lines);
    }

    public void PrintPlugins(IReadOnlyList<PluginSummaryResponse> plugins)
    {
        // the server says what is installed only in the list of installable plugins, elsewhere the column would say nothing
        var withInstalled = plugins.Any(p => p.IsInstalled is not null);
        string[] installedHeader = withInstalled ? ["installed"] : [];
        output.Table("no plugins", ["plugin", "name", "server", "release uploaded", .. installedHeader, "description"], plugins.Select(p =>
        {
            string?[] installed = withInstalled ? [p.IsInstalled is true ? "yes" : "no"] : [];
            return (IReadOnlyList<string?>)[p.Id.ToString(), p.Name, p.ServerName, ConsoleOutput.Time(p.CurrentReleaseUploadedAt),
                .. installed, p.Description];
        }));
    }

    public void PrintPlugin(PluginDetailsResponse plugin)
    {
        var lines = new List<string>
        {
            $"plugin {plugin.Id}{(plugin.IsRemoved ? ", removed" : "")}",
            $"  name {plugin.Name}",
            $"  server {plugin.ServerId}, owner {plugin.OwnerId}"
        };
        if (plugin.Description != null)
            lines.Add($"  description {plugin.Description}");

        lines.Add("  releases:");
        lines.AddRange(plugin.Releases.Select(r =>
            $"    {r.Id} {ConsoleOutput.Time(r.UploadedAt)} sha-256 {r.Hash} documentation {r.DocumentationId}{(r.Id == plugin.CurrentReleaseId ? " (current)" : "")}"));
        lines.Add("  methods of the current release:");
        lines.AddRange(Methods(plugin.Methods, "    "));
        output.Lines(lines);
    }

    public void PrintInstallations(IReadOnlyList<InstallationResponse> installations)
    {
        output.Table("no installations", ["installation", "plugin", "status", "target release", "installed release", "notes"],
            installations.Select(i =>
                (IReadOnlyList<string?>)[i.Id.ToString(), i.PluginName, i.Status, i.TargetReleaseId.ToString(),
                    i.InstalledReleaseId?.ToString(), Notes(i)]));
    }

    public void PrintInstallation(InstallationResponse installation)
    {
        var lines = new List<string>
        {
            $"installation {installation.Id}: {installation.Status}",
            $"  plugin {installation.PluginName} ({installation.PluginId})",
            $"  target release {installation.TargetReleaseId}, installed {installation.InstalledReleaseId?.ToString() ?? "none"}"
        };
        if (installation.FailureReason != null)
            lines.Add($"  failure {installation.FailureReason}");
        if (Notes(installation) is { } notes)
            lines.Add($"  {notes}");

        lines.Add(installation.Settings.Count == 0 ? "  no settings" : "  settings:");
        lines.AddRange(installation.Settings.Select(s => $"    {Describe(s)}{(s.IsOutdated ? " (outdated, not used)" : "")}"));
        lines.Add("  methods of the target release:");
        lines.AddRange(Methods(installation.Methods, "    "));

        // the consent covers what is printed here
        if (installation.Update is { } update)
        {
            lines.Add($"  methods after the update (install target {installation.Id} {update.ReleaseId} {update.DocumentationId}):");
            lines.AddRange(Methods(update.Methods, "    "));
        }

        output.Lines(lines);
    }

    // what the server tells this client to run: per method its default and fixed values
    public void PrintManifest(IReadOnlyList<ManifestEntryResponse> manifest)
    {
        if (manifest.Count == 0)
        {
            output.Line("the manifest is empty: nothing is installed on this client");
            return;
        }

        var lines = new List<string>();
        foreach (var entry in manifest)
        {
            var installed = entry.InstalledReleaseId == entry.ReleaseId ? "installed" : $"installed {entry.InstalledReleaseId?.ToString() ?? "none"}";
            lines.Add($"{entry.PluginName} installation {entry.PluginInstallationId}: release {entry.ReleaseId} ({installed})");
            foreach (var method in entry.Methods)
                lines.Add($"  {method.MethodKey}{Values(" default", method.DefaultValues)}{Values(" fixed", method.FixedValues)}");
        }

        output.Lines(lines);
    }

    // the plugins as this client runs them, with the values the manifest sets for their functions
    public void PrintLocal(IReadOnlyList<InstallationView> plugins, IReadOnlyList<ManifestEntryResponse> manifest)
    {
        if (plugins.Count == 0)
        {
            output.Line("no plugins on this client");
            return;
        }

        var methods = manifest.ToDictionary(e => e.PluginInstallationId, e => e.Methods.ToDictionary(m => m.MethodKey));
        var lines = new List<string>();
        foreach (var plugin in plugins)
        {
            var release = plugin.InstalledReleaseId == plugin.TargetReleaseId
                ? $"release {plugin.TargetReleaseId}"
                : $"release {plugin.InstalledReleaseId?.ToString() ?? "none"}, target {plugin.TargetReleaseId}";
            lines.Add($"{plugin.PluginName} installation {plugin.InstallationId}: {plugin.State}, {Mode(plugin.Execution)}, {release}");
            if (plugin.Error != null)
                lines.Add($"  error {plugin.Error}");

            foreach (var function in plugin.Functions)
            {
                var method = methods.GetValueOrDefault(plugin.InstallationId)?.GetValueOrDefault(function);
                lines.Add(method is null
                    ? $"  {function}"
                    : $"  {function}{Values(" default", method.DefaultValues)}{Values(" fixed", method.FixedValues)}");
            }
        }

        output.Lines(lines);
    }

    // one setting, e.g. fixed_parameter_value Weather.Get city = "Oslo"
    public static string Describe(InstallationSettingResponse setting)
    {
        return $"{setting.Kind} {setting.MethodKey}{(setting.ParameterName is null ? "" : $" {setting.ParameterName} = {setting.ValueJson}")}";
    }

    private static IEnumerable<string> Methods(IReadOnlyList<MethodResponse> methods, string indent)
    {
        foreach (var method in methods)
        {
            var parameters = string.Join(", ", method.Parameters.Select(p => $"{TypeName(p.Type)} {p.Name}{(p.IsRequired ? "" : $" = {p.DefaultJson}")}"));
            var returns = method.Returns is null ? "void" : TypeName(method.Returns);
            yield return $"{indent}{method.Key}({parameters}) -> {returns}";
            if (method.Description != null)
                yield return $"{indent}  {method.Description}";

            foreach (var parameter in method.Parameters.Where(p => p.Description != null || p.IsConfigurable || p.IsHidden))
            {
                var flags = string.Join(", ", new[] { parameter.IsConfigurable ? "configurable" : null, parameter.IsHidden ? "hidden" : null }
                    .OfType<string>());
                yield return $"{indent}  {parameter.Name}: {parameter.Description}{(flags.Length > 0 ? $" ({flags})" : "")}".TrimEnd();
            }
        }
    }

    private static string TypeName(TypeDescription type)
    {
        var name = type.Kind == TypeKind.Array && type.Items is { } items ? $"{TypeName(items)}[]" : type.Kind.ToString().ToLowerInvariant();
        return type.Nullable ? name + "?" : name;
    }

    private static string Values(string label, IReadOnlyList<ManifestValueResponse> values)
    {
        return values.Count == 0 ? "" : $"{label} {string.Join(", ", values.Select(v => $"{v.ParameterName}={v.ValueJson}"))}";
    }

    private static string? Notes(InstallationResponse installation)
    {
        var notes = new List<string>();
        if (installation.Update is { } update)
            notes.Add($"{(update.ReleaseId == installation.TargetReleaseId ? "a new documentation" : "a newer release")} waits: install show <installationId>");
        if (installation.IsPluginRemoved)
            notes.Add("the plugin was removed");

        return notes.Count > 0 ? string.Join("; ", notes) : null;
    }

    private static string Mode(PluginExecutionMode mode)
    {
        return mode == PluginExecutionMode.IsolatedConsole ? "own window" : "in this process";
    }
}
