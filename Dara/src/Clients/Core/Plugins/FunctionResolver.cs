using System.Reflection;
using Dara.Shared.Contracts.Plugins;

namespace Dara.Clients.Core.Plugins;

// the light check of TASK-ENG-034-D09 A: a function of the server is exactly one public instance method of a public,
// concrete, non-generic type with a public constructor without parameters, as the reader of the server found it
internal static class FunctionResolver
{
    // the name of the function on the server: the short name of the type and the method (ToolDto.Name, the step)
    public static string FunctionName(ClientFunctionDto function)
    {
        var typeName = function.TypeName;
        return $"{typeName[(typeName.LastIndexOfAny(['.', '+']) + 1)..]}.{function.MethodName}";
    }

    public static (Type Type, MethodInfo Method)? Resolve(Assembly assembly, ClientFunctionDto function, out string? problem)
    {
        var type = assembly.GetType(function.TypeName, throwOnError: false);
        if (type is null)
        {
            problem = $"{function.TypeName} is not in the release";
            return null;
        }

        if (!type.IsPublic || type.IsAbstract || type.IsGenericTypeDefinition || type.GetConstructor(Type.EmptyTypes) is null)
        {
            problem = $"{function.TypeName} is not a public concrete class with a public constructor without parameters";
            return null;
        }

        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.Name == function.MethodName && m.DeclaringType != typeof(object) && !m.IsGenericMethodDefinition)
            .ToList();
        if (methods.Count != 1)
        {
            problem = $"{FunctionName(function)} has {methods.Count} public methods of that name, not one";
            return null;
        }

        problem = null;
        return (type, methods[0]);
    }
}
