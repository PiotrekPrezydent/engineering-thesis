using System.Text;
using Dara.DevTools.Parts;
using Dara.DevTools.Stacks;

namespace Dara.DevTools.Commands;

// the help of the command line: the commands, the parts, the stacks and examples
public static class HelpText
{
    public static string Of(CommandRegistry registry)
    {
        var text = new StringBuilder();
        text.AppendLine("Dara DevTools: without arguments the menu, with arguments one command; the parts a command starts keep running");
        text.AppendLine("(the state is in Dara/.data/devtools/state.json, the logs in Dara/.data/devtools/logs/). Exit code 0 done, 1 failed, 2 wrong use.");
        text.AppendLine();
        text.AppendLine("Commands:");
        foreach (var command in registry.Commands)
            text.AppendLine($"  {command.Usage}").AppendLine($"      {command.Summary}");

        text.AppendLine();
        text.AppendLine($"Parts: {string.Join(", ", new PartCatalog().Names)} (a client is client-cli:dt-<name>)");
        text.AppendLine("Stacks:");
        foreach (var stack in StackCatalog.All)
            text.AppendLine($"  {stack.Name}: {string.Join(", ", stack.Parts)}{(stack.DefaultSeed is null ? "" : $", seed {stack.DefaultSeed}")} - {stack.Description}");

        text.AppendLine();
        text.AppendLine("Examples:");
        text.AppendLine("  up backend                 SQL Server, migrations with the seed dev, file storage, the api with the panel");
        text.AppendLine("  up backend --reset         the same on empty databases");
        text.AppendLine("  up sql-server migrations   only these parts and what they need");
        text.AppendLine("  status --json              the parts for a script or an agent");
        text.AppendLine("  logs api --follow          the log of the api until Ctrl+C");
        text.AppendLine("  client --account bob --name Bob-Laptop --no-isolated-console");
        text.AppendLine("  down                       everything the tool started");
        return text.ToString().TrimEnd();
    }
}
