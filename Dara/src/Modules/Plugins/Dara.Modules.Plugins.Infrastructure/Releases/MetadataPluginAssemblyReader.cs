using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Types;
using static Dara.Modules.Plugins.Infrastructure.Releases.CustomAttributeDataExtensions;

namespace Dara.Modules.Plugins.Infrastructure.Releases;

// reads a plugin .dll with MetadataLoadContext, so no code of the plugin ever runs on the server; a new context per file,
// everything is copied to plain records before it is disposed
public sealed class MetadataPluginAssemblyReader : IPluginAssemblyReader
{
    // the shared framework of the running server, only Microsoft.NETCore.App
    private static readonly Lazy<string[]> FrameworkPaths =
        new(() => Directory.GetFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll"));

    public AssemblyReadResult Read(byte[] assembly)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(assembly));

        try
        {
            return ReadAssembly(assembly, hash);
        }
        catch (Exception exception) when (exception is BadImageFormatException or FileNotFoundException or FileLoadException
                                              or TypeLoadException or ReflectionTypeLoadException or NotSupportedException)
        {
            return Rejected($"the file cannot be read: {exception.Message}");
        }
    }

    private static AssemblyReadResult ReadAssembly(byte[] bytes, string hash)
    {
        var frameworkNames = FrameworkPaths.Value.Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.OrdinalIgnoreCase);
        using var context = new MetadataLoadContext(new PathAssemblyResolver(FrameworkPaths.Value));

        Assembly assembly;
        try
        {
            assembly = context.LoadFromByteArray(bytes);
        }
        catch (BadImageFormatException exception)
        {
            return Rejected($"the file is not a .NET assembly: {exception.Message}");
        }

        var name = assembly.GetName();
        if (frameworkNames.Contains(name.Name!))
        {
            return Rejected($"assembly name {name.Name} is a name of .NET");
        }

        // a signature with a type of such an assembly throws only when its parameters are read, so this goes first
        var references = assembly.GetReferencedAssemblies()
            .Where(r => !frameworkNames.Contains(r.Name!))
            .Select(r => $"reference outside .NET: {r.Name}, a plugin is one .dll using only .NET")
            .ToList();
        if (references.Count > 0)
        {
            return new AssemblyRejected(references);
        }

        var problems = new List<string>();
        var functions = new List<FunctionSignature>();
        var hints = new List<FunctionHint>();
        var names = new List<string>();

        foreach (var type in assembly.GetTypes().Where(IsFunctionClass))
        {
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(m => IsFunctionMethod(m, assembly)))
            {
                names.Add($"{type.Name}.{method.Name}");
                ReadMethod(type, method, assembly, functions, hints, problems);
            }
        }

        foreach (var repeated in names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            problems.Add($"{repeated.Key}: overloads and names differing only in letter case are not supported");
        }

        if (names.Count == 0)
        {
            problems.Add("the file has no functions: public methods of public classes with a public parameterless constructor");
        }

        return problems.Count > 0
            ? new AssemblyRejected(problems)
            : new AssemblyRead(new AssemblyContents(hash, Version(assembly, name), functions, hints));
    }

    // 3a: public, non-abstract, non-generic classes with a public parameterless constructor; static classes are abstract
    private static bool IsFunctionClass(Type type)
    {
        return type is { IsClass: true, IsPublic: true, IsAbstract: false, ContainsGenericParameters: false }
            && type.GetConstructor(BindingFlags.Public | BindingFlags.Instance, Type.EmptyTypes) is not null;
    }

    // 3a: methods of the plugin itself, no accessors, no record members, no overridden object methods; GetBaseDefinition
    // is not supported, so object methods are found by signature
    private static bool IsFunctionMethod(MethodInfo method, Assembly plugin)
    {
        if (method.IsSpecialName || method.DeclaringType?.Assembly != plugin
            || method.GetCustomAttributesData().Has(CompilerServices + "CompilerGeneratedAttribute"))
        {
            return false;
        }

        var parameters = method.GetParameters();
        return (method.Name, parameters.Length) switch
        {
            ("ToString" or "GetHashCode" or "GetType" or "Finalize", 0) => false,
            ("Equals", 1) => parameters[0].ParameterType.FullName != "System.Object",
            _ => true
        };
    }

    // a method with any problem gives only problems, the author fixes them and uploads again
    private static void ReadMethod(Type type, MethodInfo method, Assembly plugin, List<FunctionSignature> functions,
        List<FunctionHint> hints, List<string> problems)
    {
        var functionName = $"{type.Name}.{method.Name}";
        var problemsBefore = problems.Count;

        if (method.IsGenericMethodDefinition)
        {
            problems.Add($"{functionName}: generic methods are not supported");
        }

        var parameters = new List<ParameterSignature>();
        var parameterHints = new List<ParameterHint>();
        foreach (var parameter in method.GetParameters())
        {
            var read = ReadParameter(parameter, functionName, plugin, problems);
            if (read is null)
            {
                continue;
            }

            parameters.Add(read);
            if (parameter.GetCustomAttributesData().StringArgument(Description) is { Length: > 0 } description)
            {
                parameterHints.Add(new ParameterHint(read.Name, description));
            }
        }

        var returns = ReadResult(method.ReturnParameter, functionName, plugin, problems);
        if (problems.Count > problemsBefore)
        {
            return;
        }

        functions.Add(new FunctionSignature(type.FullName!, method.Name, parameters, returns));

        var methodDescription = method.GetCustomAttributesData().StringArgument(Description);
        if (!string.IsNullOrWhiteSpace(methodDescription) || parameterHints.Count > 0)
        {
            hints.Add(new FunctionHint(functionName, methodDescription, parameterHints));
        }
    }

    // null when the parameter is left out (a cancellation token) or has a problem
    private static ParameterSignature? ReadParameter(ParameterInfo parameter, string functionName, Assembly plugin, List<string> problems)
    {
        var where = $"{functionName}({parameter.Name})";
        var type = parameter.ParameterType;

        if (type.IsByRef)
        {
            problems.Add($"{where}: ref, out and in parameters are not supported");
            return null;
        }

        if (type.FullName == "System.Threading.CancellationToken")
        {
            return null;
        }

        var attributes = parameter.GetCustomAttributesData();
        var read = ParameterTypeReader.Read(type, plugin, () => NullabilityReader.Read(parameter, 0), attributes, where, problems);
        if (read is null)
        {
            return null;
        }

        var (hasDefault, defaultJson) = DefaultValueReader.Read(parameter, attributes);

        // a parameter that defaults to null takes null
        if (defaultJson == "null")
        {
            read = read with { IsNullable = true };
        }

        if (defaultJson is not null && read.Validate(defaultJson) is { Count: > 0 } defaultProblems)
        {
            problems.Add($"{where}: default value {defaultJson} {string.Join(", ", defaultProblems)}");
            return null;
        }

        return new ParameterSignature(parameter.Name!, read, !hasDefault, defaultJson);
    }

    // Task, ValueTask and void have no result, Task<T> and ValueTask<T> give T
    private static TypeDescription? ReadResult(ParameterInfo returnParameter, string functionName, Assembly plugin, List<string> problems)
    {
        var type = returnParameter.ParameterType;
        if (type.FullName is "System.Void" or "System.Threading.Tasks.Task" or "System.Threading.Tasks.ValueTask")
        {
            return null;
        }

        var where = $"{functionName} result";
        var attributes = returnParameter.GetCustomAttributesData();
        if (type.IsGenericType && type.GetGenericTypeDefinition().FullName is "System.Threading.Tasks.Task`1" or "System.Threading.Tasks.ValueTask`1")
        {
            return ParameterTypeReader.Read(type.GetGenericArguments()[0], plugin, () => NullabilityReader.Read(returnParameter, 1), attributes, where, problems);
        }

        return ParameterTypeReader.Read(type, plugin, () => NullabilityReader.Read(returnParameter, 0), attributes, where, problems);
    }

    // the informational version keeps labels like -beta, the commit after + is dropped
    private static string Version(Assembly assembly, AssemblyName name)
    {
        var informational = assembly.GetCustomAttributesData().StringArgument("System.Reflection.AssemblyInformationalVersionAttribute");

        return !string.IsNullOrWhiteSpace(informational) ? informational.Split('+')[0] : name.Version?.ToString() ?? "0.0.0";
    }

    private static AssemblyRejected Rejected(string problem)
    {
        return new AssemblyRejected([problem]);
    }
}
