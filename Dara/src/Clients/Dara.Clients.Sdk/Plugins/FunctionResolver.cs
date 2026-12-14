using System.Reflection;
using Dara.Contracts.Plugins.Responses;

namespace Dara.Clients.Sdk.Plugins;

// a light check: a method of the manifest is exactly one public instance method of a public, concrete, non-generic type
// with a public constructor without parameters, as the reader of the server found it
internal static class FunctionResolver
{
    public static (Type Type, MethodInfo Method)? Resolve(Assembly assembly, ManifestMethodResponse function, out string? problem)
    {
        var type = assembly.GetType(function.TypeFullName, throwOnError: false);
        if (type is null)
        {
            problem = $"{function.TypeFullName} is not in the release";
            return null;
        }

        if (!type.IsPublic || type.IsAbstract || type.IsGenericTypeDefinition || type.GetConstructor(Type.EmptyTypes) is null)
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
}
