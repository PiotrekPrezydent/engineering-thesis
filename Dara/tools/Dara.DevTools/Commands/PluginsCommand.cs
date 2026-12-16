using System.ComponentModel;
using Dara.DevTools.Clients;
using Dara.DevTools.Environment;
using Dara.DevTools.Parts;
using Dara.DevTools.Plugins;

namespace Dara.DevTools.Commands;

// plugins [list | upload <plugin> [--account a]]: the plugins built in artifacts/plugins; the menu chooses one and calls
// its functions the way a client does (ArgumentReader, FunctionCall) or uploads it to the running api as the account:
// the .dll with <plugin>.documentation.json as its documentation, a new plugin or a new release of it
public sealed class PluginsCommand : DevCommand
{
    private const string List = "list";
    private const string Upload = "upload";

    public PluginsCommand(PartContext context) : base(context)
    {
    }

    public override string Name => "plugins";
    public override string Usage => $"plugins [{List} | {Upload} <plugin> [--account <a>]]";
    public override string Summary => "Plugins: call a function, upload one to the server";
    public override IReadOnlyCollection<string> Switches => ["--account"];

    public override async Task<int> RunAsync(CommandLine line)
    {
        var builds = PluginCatalog.Find(Context.Paths.PluginBuilds);
        if (builds.Count == 0)
            Context.Say("no plugin builds in artifacts/plugins; build the solution first");

        if (line.Interactive)
            return await MenuAsync(builds);

        switch (line.Positional)
        {
            case [] or [List]:
                foreach (var build in builds)
                    Context.Say($"{build.Name}: {Context.Paths.Show(build.DllPath)}{(PluginCatalog.DocumentationFile(Context.Paths.PluginSources, build) is null ? ", no documentation" : "")}");
                return Done;

            case [Upload, var name]:
                var chosen = builds.FirstOrDefault(b => b.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
                    || b.Name.Equals("Dara.Plugins." + name, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidOperationException($"no build of the plugin {name} in artifacts/plugins");
                return await UploadAsync(chosen, line.Value("--account") ?? SeedAccounts.All[0]) ? Done : Failed;

            default:
                throw new ArgumentException("unknown arguments of plugins");
        }
    }

    private async Task<int> MenuAsync(IReadOnlyList<PluginBuild> builds)
    {
        var prompt = Context.Prompt;
        if (!prompt.TryChoose("Plugin", builds, b => b.Name, out var build))
            return Done;

        if (!prompt.TryChoose(build.Name, ["call a function", "upload to the server"], a => a, out var action))
            return Done;

        if (action == "upload to the server")
            return prompt.TryChoose("Account", SeedAccounts.All, a => a, out var account) && !await UploadAsync(build, account) ? Failed : Done;

        var context = PluginCatalog.Load(build, out var assembly);
        try
        {
            var functions = PluginCatalog.FunctionsOf(assembly);
            var reader = new ArgumentReader(prompt);
            while (prompt.TryChoose($"Function of {build.Name}", functions, Describe, out var function))
            {
                var arguments = reader.Read(function.Method);
                if (arguments is null)
                    continue;

                var outcome = await FunctionCall.InvokeAsync(function, arguments);
                prompt.Say(outcome.Succeeded ? $"{function.Name} returned {outcome.Text}" : $"{function.Name} failed: {outcome.Text}");
            }
        }
        finally
        {
            context.Unload();
        }

        return Done;
    }

    private async Task<bool> UploadAsync(PluginBuild build, string account)
    {
        if (SeedAccounts.Password(Context.Env) is not { } password)
        {
            Context.Say($"x no {SeedAccounts.PasswordKey} in {Context.Env.Migrations.Name}: {EnvironmentCheck.SetupFix}");
            return false;
        }

        var documentation = PluginCatalog.DocumentationFile(Context.Paths.PluginSources, build);
        var server = Supervisor.Catalog.Get(PartCatalog.Api).Address(Context)!;
        using var panel = new PanelApi(server);
        try
        {
            if (!await panel.SignInAsync(account, password))
            {
                Context.Say($"x the account {account} was refused");
                return false;
            }

            var json = documentation is null ? null : await File.ReadAllTextAsync(documentation);
            Context.Say($"{await panel.UploadPluginAsync(build.Name, build.DllPath, json)} ({(documentation is null ? "no documentation" : Context.Paths.Show(documentation))})");
            return true;
        }
        catch (HttpRequestException)
        {
            Context.Say($"x the api does not answer at {server}; start it first (up backend)");
            return false;
        }
    }

    private static string Describe(PluginFunction function)
    {
        var parameters = string.Join(", ", function.Method.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"));
        var description = function.Method.GetCustomAttributes(typeof(DescriptionAttribute), false)
            .Cast<DescriptionAttribute>().FirstOrDefault()?.Description;
        return description is null ? $"{function.Name}({parameters})" : $"{function.Name}({parameters}) - {description}";
    }
}
