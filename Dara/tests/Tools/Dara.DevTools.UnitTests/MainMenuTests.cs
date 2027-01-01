using Dara.DevTools.Commands;
using Dara.DevTools.Environment;
using Dara.DevTools.Interaction;
using Dara.DevTools.Parts;
using Dara.DevTools.Parts.Clients;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.State;

namespace Dara.DevTools.UnitTests;

public sealed class MainMenuTests : IDisposable
{
    private const int MaxWords = 5;

    private readonly string _folder = Directory.CreateTempSubdirectory("dara-devtools-").FullName;
    private readonly StringWriter _output = new();

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    // a part with its state too
    [Fact]
    public void ItemsHaveAtMostFiveWords()
    {
        var catalog = new PartCatalog();
        var parts = catalog.Names.Append(CliClientPart.Default.Name)
            .Select(n => new RunStateEntry(n, PartKind.Job, LaunchMode.Background, StartedBy.Menu, null, DateTime.UtcNow, null) { ExitCode = 1 }).ToList();
        new RunStateStore(new DevPaths(_folder).StateFile).Update(state => state with { Parts = parts });
        var context = NewContext(catalog);

        var main = new MainMenu(new CommandRegistry(context), context).Items;
        var processes = new ProcessesMenu(context).Items();

        Assert.True(processes.Count > parts.Count);
        Assert.All(main.Concat(main.SelectMany(i => i.Items)).Concat(processes), item =>
        {
            var words = $"{item.Label} {item.State?.Invoke().Word}".Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Assert.InRange(words.Length, 1, MaxWords);
            Assert.DoesNotContain('(', item.Label);
        });
    }

    // a redirected input and output: the submenu and the command of its item lead to the same place
    [Fact]
    public async Task MenuWithoutAConsoleIsNumberedText()
    {
        var context = NewContext(new PartCatalog([]), "tools", "4", "0", "status", "q", "status");

        await new MainMenu(new CommandRegistry(context), context).RunAsync();

        var lines = _output.ToString().Split(System.Environment.NewLine);
        Assert.Contains("  1. Start everything", lines);
        Assert.Contains("  q. Quit", lines);
        Assert.Equal(2, lines.Count(l => l.Contains("no parts", StringComparison.Ordinal)));
        Assert.DoesNotContain('\u001b', _output.ToString());
    }

    private PartContext NewContext(PartCatalog catalog, params string[] answers)
    {
        var paths = new DevPaths(_folder);
        var env = EnvFileSet.Read(paths);
        var supervisor = new ProcessSupervisor(new RunStateStore(paths.StateFile), catalog);
        var prompt = new Prompt(new StringReader(string.Join(System.Environment.NewLine, answers)), _output);
        var context = new PartContext(paths, env, SecretRedactor.From(env), prompt, supervisor);
        supervisor.Attach(context);
        return context;
    }
}
