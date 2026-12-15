using System.Reflection;
using Dara.Contracts.Plugins.Responses;

namespace Dara.Clients.Sdk.Plugins.Loading;

// a light check: a method of the manifest is exactly one public instance method of a public, concrete, non-generic class
// with a public constructor without parameters; other classes are skipped, as the reader of the server skips them
internal static class FunctionResolver
{
    // Class.Method, the key of a method in the manifest, in a tool call and in a tool
    public static string MethodKey(string typeFullName, string methodName)
    {
        return $"{typeFullName[(typeFullName.LastIndexOf('.') + 1)..]}.{methodName}";
    }

    public static (Type Type, MethodInfo Method)? Resolve(Assembly assembly, ManifestMethodResponse function, out string? problem)
    {
        var type = assembly.GetType(function.TypeFullName, throwOnError: false);
        if (type is null)
        {
            problem = $"{function.TypeFullName} is not in the release";
            return null;
        }

        if (!IsPluginClass(type))
        {
            problem = $"{function.TypeFullName} is not a public concrete class with a public constructor without parameters";
            return null;
        }

        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.Name == function.MethodName && m.DeclaringType != typeof(object) && !m.IsGenericMethodDefinition)
            .ToList();
        if (methods.Count != 1)
        {
            problem = $"{function.MethodKey} has {methods.Count} public methods of that name, not one";
            return null;
        }

        problem = null;
        return (type, methods[0]);
    }

    private static bool IsPluginClass(Type type)
    {
        return type is { IsClass: true, IsPublic: true, IsAbstract: false, ContainsGenericParameters: false }
            && type.GetConstructor(BindingFlags.Public | BindingFlags.Instance, Type.EmptyTypes) is not null;
    }
}
