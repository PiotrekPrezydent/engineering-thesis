using System.Reflection;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Plugins.Infrastructure;

namespace Dara.Api.IntegrationTests;

// what a module may use of another one and what the host may use of a module; the compiler does not refuse it, because
// a reference to a project brings the projects behind it
public class ModuleBoundariesTests
{
    private const string Modules = "Dara.Modules.";

    private static readonly Assembly[] Infrastructures =
    [
        typeof(AuthorizationModule).Assembly, typeof(GroupsModule).Assembly, typeof(IdentityModule).Assembly, typeof(PluginsModule).Assembly
    ];

    public static TheoryData<string> ModuleAssemblies => new(AssembliesOfModules().Select(a => a.GetName().Name!));

    [Fact]
    public void HostUsesNoDomainOfAModule()
    {
        Assert.DoesNotContain(ReferencesOf(typeof(Program).Assembly), name => name.StartsWith(Modules) && name.EndsWith(".Domain"));
    }

    [Theory]
    [MemberData(nameof(ModuleAssemblies))]
    public void ModuleUsesOnlyTheIntegrationOfAnotherModule(string assembly)
    {
        var module = string.Join('.', assembly.Split('.').Take(3)) + ".";

        Assert.All(ReferencesOf(Load(assembly)).Where(name => name.StartsWith(Modules) && !name.StartsWith(module)),
            name => Assert.EndsWith(".Integration", name));
    }

    // the caller of a module gives and gets simple values, so the domain can change without him
    [Theory]
    [MemberData(nameof(ModuleAssemblies))]
    public void PublicCommandsAndQueriesHaveNoTypeOfTheDomain(string assembly)
    {
        var requests = Load(assembly).GetExportedTypes().Where(IsRequest).ToList();

        Assert.All(requests, request => Assert.Empty(DomainTypesIn(request)));
    }

    private static IEnumerable<string> ReferencesOf(Assembly assembly) => assembly.GetReferencedAssemblies().Select(a => a.Name!);

    private static Assembly Load(string name) => AssembliesOfModules().Single(a => a.GetName().Name == name);

    private static List<Assembly> AssembliesOfModules()
    {
        return Infrastructures
            .SelectMany(i => ReferencesOf(i).Where(name => name.StartsWith(Modules)).Select(Assembly.Load).Append(i))
            .Distinct()
            .ToList();
    }

    private static bool IsRequest(Type type)
    {
        return !type.IsAbstract && type.GetInterfaces().Any(i => i == typeof(ICommand)
            || (i.IsGenericType && (i.GetGenericTypeDefinition() == typeof(ICommand<>) || i.GetGenericTypeDefinition() == typeof(IQuery<>))));
    }

    // the fields of the request and of its result, as deep as they go
    private static List<Type> DomainTypesIn(Type request)
    {
        var seen = new HashSet<Type>();
        var waiting = new Queue<Type>([request, .. request.GetInterfaces().SelectMany(i => i.GetGenericArguments())]);
        while (waiting.TryDequeue(out var type))
        {
            if (!seen.Add(type))
                continue;

            foreach (var inner in type.GetGenericArguments())
                waiting.Enqueue(inner);

            if (type.Assembly.GetName().Name!.StartsWith("Dara."))
            {
                foreach (var property in type.GetProperties())
                    waiting.Enqueue(property.PropertyType);
            }
        }

        return seen.Where(t => t.Assembly.GetName().Name is { } name && name.StartsWith(Modules) && name.EndsWith(".Domain")).ToList();
    }
}
