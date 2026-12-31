using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Plugins.Signatures;
using Dara.Modules.Plugins.Domain.Types;
using static Dara.Modules.Plugins.Infrastructure.Releases.CustomAttributeDataExtensions;

namespace Dara.Modules.Plugins.Infrastructure.Releases;

// reads a plugin .dll with MetadataLoadContext, so no code of the plugin ever runs on the server; a new context per file,
// everything is copied to plain records before it is disposed
internal sealed class MetadataPluginAssemblyReader : IPluginAssemblyReader
{
    // the classes of a plugin times the methods each of them inherits
    private const int MaxMethodsLookedAt = 100_000;

    // the shared framework of the running server, only Microsoft.NETCore.App
    private static readonly Lazy<FrameworkAssemblies> Framework = new(ReadFramework);

    public AssemblyReadResult Read(byte[] assembly)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(assembly));
        var framework = Framework.Value;

        try
        {
            return ReadAssembly(assembly, hash, framework);
        }
        // only the bytes of the file are read here, and broken metadata throws nearly any exception (InvalidCast,
        // IndexOutOfRange, ...), so each of them is about the file
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return Rejected("the file cannot be read, its metadata is broken");
        }
    }

    private static AssemblyReadResult ReadAssembly(byte[] bytes, string hash, FrameworkAssemblies framework)
    {
        using var context = new MetadataLoadContext(new PathAssemblyResolver(framework.Paths));

        Assembly assembly;
        try
        {
            assembly = context.LoadFromByteArray(bytes);
        }
        catch (BadImageFormatException)
        {
            return Rejected("the file is not a .NET assembly");
        }

        // before anything reads a type
        if (AssemblyShape.FindProblem(bytes) is { } problem)
        {
            return Rejected(problem);
        }

        var name = assembly.GetName().Name!;
        if (framework.Names.Contains(name))
        {
            return Rejected($"assembly name {name} is a name of .NET");
        }

        // a signature with a type of such an assembly throws only when its parameters are read, so this goes first
        var references = assembly.GetReferencedAssemblies()
            .Where(r => !framework.Names.Contains(r.Name!))
            .Select(r => $"reference outside .NET: {r.Name}, a plugin is one .dll using only .NET")
            .ToList();
        if (references.Count > 0)
        {
            return new AssemblyRejected(references);
        }

        var problems = new List<string>();
        var methods = new List<MethodSignature>();
        var keys = new List<string>();
        var lookedAt = 0;

        foreach (var type in assembly.GetTypes().Where(IsPluginClass))
        {
            var typeMethods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance);
            lookedAt += typeMethods.Length;
            if (lookedAt > MaxMethodsLookedAt)
            {
                return Rejected($"the classes of the file have more than {MaxMethodsLookedAt} methods together with the inherited ones");
            }

            foreach (var method in typeMethods.Where(m => IsPluginMethod(m, assembly)))
            {
                keys.Add($"{type.Name}.{method.Name}");
                ReadMethod(type, method, assembly, methods, problems);
            }
        }

        foreach (var repeated in keys.GroupBy(k => k, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            problems.Add($"{repeated.Key}: overloads and names differing only in letter case are not supported");
        }

        if (keys.Count == 0)
        {
            problems.Add("the file has no methods: public methods of public classes with a public parameterless constructor");
        }

        return problems.Count > 0
            ? new AssemblyRejected(problems)
            : new AssemblyRead(new AssemblyContents(hash, methods));
    }

    // the directory of the runtime also has native libraries, whose names are free for a plugin
    private static FrameworkAssemblies ReadFramework()
    {
        var paths = Directory.GetFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll").Where(IsManaged).ToArray();
        return new FrameworkAssemblies(paths, paths.Select(p => Path.GetFileNameWithoutExtension(p)).ToHashSet(StringComparer.OrdinalIgnoreCase));
    }

    private static bool IsManaged(string path)
    {
        using var file = new PEReader(File.OpenRead(path));
        return file.HasMetadata && file.GetMetadataReader().IsAssembly;
    }

    // public, non-abstract, non-generic classes with a public parameterless constructor, other classes are helpers of the
    // plugin; static classes are abstract
    private static bool IsPluginClass(Type type)
    {
        return type is { IsClass: true, IsPublic: true, IsAbstract: false, ContainsGenericParameters: false }
            && type.GetConstructor(BindingFlags.Public | BindingFlags.Instance, Type.EmptyTypes) is not null;
    }

    // methods of the plugin itself, no accessors, no record members, no overridden object methods; GetBaseDefinition
    // is not supported, so object methods are found by signature
    private static bool IsPluginMethod(MethodInfo method, Assembly plugin)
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

    // a method with any problem gives only problems, the author fixes them and uploads again; descriptions come from the
    // documentation, never from attributes
    private static void ReadMethod(Type type, MethodInfo method, Assembly plugin, List<MethodSignature> methods, List<string> problems)
    {
        var methodKey = $"{type.Name}.{method.Name}";
        var problemsBefore = problems.Count;

        if (method.IsGenericMethodDefinition)
        {
            problems.Add($"{methodKey}: generic methods are not supported");
        }

        var parameters = method.GetParameters()
            .Select(p => ReadParameter(p, methodKey, plugin, problems))
            .OfType<ParameterSignature>()
            .ToList();
        var returnType = ReadResult(method.ReturnParameter, methodKey, plugin, problems);

        if (problems.Count == problemsBefore)
        {
            methods.Add(new MethodSignature(type.FullName!, method.Name, parameters, returnType));
        }
    }

    // null when the parameter is left out (a cancellation token) or has a problem
    private static ParameterSignature? ReadParameter(ParameterInfo parameter, string methodKey, Assembly plugin, List<string> problems)
    {
        var where = $"{methodKey}({parameter.Name})";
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
    private static TypeDescriptor? ReadResult(ParameterInfo returnParameter, string methodKey, Assembly plugin, List<string> problems)
    {
        var type = returnParameter.ParameterType;
        if (type.FullName is "System.Void" or "System.Threading.Tasks.Task" or "System.Threading.Tasks.ValueTask")
        {
            return null;
        }

        var where = $"{methodKey} result";
        var attributes = returnParameter.GetCustomAttributesData();
        if (type.IsGenericType && type.GetGenericTypeDefinition().FullName is "System.Threading.Tasks.Task`1" or "System.Threading.Tasks.ValueTask`1")
        {
            return ParameterTypeReader.Read(type.GetGenericArguments()[0], plugin, () => NullabilityReader.Read(returnParameter, 1), attributes, where, problems);
        }

        return ParameterTypeReader.Read(type, plugin, () => NullabilityReader.Read(returnParameter, 0), attributes, where, problems);
    }

    private static AssemblyRejected Rejected(string problem)
    {
        return new AssemblyRejected([problem]);
    }

    private sealed record FrameworkAssemblies(string[] Paths, HashSet<string> Names);
}
