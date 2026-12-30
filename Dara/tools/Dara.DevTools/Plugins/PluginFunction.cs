using System.Reflection;

namespace Dara.DevTools.Plugins;

// a function as the server and the client see it (Dara.Clients.Sdk FunctionResolver): the only public instance method
// of its name in a public, concrete, non-generic class with a public constructor without parameters
public sealed record PluginFunction(Type Type, MethodInfo Method)
{
    public string Name => $"{Type.Name}.{Method.Name}";
}
