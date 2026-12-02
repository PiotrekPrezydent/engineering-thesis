using System.Reflection;
using System.Text.RegularExpressions;
using Dara.Clients.Cli.Common.Extensions;

namespace Dara.Clients.Cli.Common.CLI;

public class CLILineInterpreter
{
    private Dictionary<string, Func<string[], Task>> _handlers;

    public CLILineInterpreter()
    {
        _handlers = new();
    }

    public void BindObjectCommands(object commandsObject)
    {
        var commandObjectType = commandsObject.GetType();
        var commandMethods = commandObjectType.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(m => m.CustomAttributes.Any(a => a.AttributeType == typeof(CLICommand)));
        
        foreach (var commandMethod in commandMethods)
        {
            CLICommand command = commandMethod.GetCustomAttribute(typeof(CLICommand)) as CLICommand;
            foreach (var name in command.CommandNames)
                _handlers.Add(name, args => SafeExecute(commandMethod,commandsObject, args));
        }
    }
    
    public async Task HandleAsync(string consoleLine)
    {
        // words in double quotes stay one argument, e.g. a message with spaces
        var split = Regex.Matches(consoleLine, "\"([^\"]*)\"|(\\S+)")
            .Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value)
            .ToArray();

        string commandName = split[0];
        string[] commandArgs = split.Skip(1).ToArray();
        
        if (_handlers.TryGetValue(commandName, out var handler))
            await handler(commandArgs);
        else
            Console.WriteLine($"Command {commandName} not found");
    }
    
    //this should be awaiting invoke
    async Task SafeExecute(MethodInfo method, object instance, params object[] args)
    {
        if (method.CanBeCalledWithArgs(args))
        {
            Task t = (Task)method.Invoke(instance, args);
            await t;
        }
        else
        {
            var providenArgs = args.ValuesWithType().ElementsToString().EnsureText();
            var expectedArgs = method.MethodParametersAsDictionary().ElementsToString().EnsureText();
            
            Console.WriteLine($"wrong parameters for method: {method.Name}\nExpected:\n{expectedArgs}\nBut provided\n{providenArgs}");
        }
        
    }
}