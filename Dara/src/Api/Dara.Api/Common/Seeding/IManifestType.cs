using System.Reflection;

namespace Dara.Api.Common.Seeding;

// a value a seed declares under a key of the manifest; ManifestTypeAttribute names the section of the manifest that
// lists its keys, so values in module files carry no $type (TASK-ENG-060-D02)
public interface IManifestType;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ManifestTypeAttribute(string section) : Attribute
{
    public string Section { get; } = section;
}

// creates what one declaration describes through the api of its module and returns the id its key gets
public interface IManifestDeclarationHandler<in TType> where TType : IManifestType
{
    Task<Guid> HandleAsync(TType value, SeedContext context, CancellationToken cancellationToken);
}

// a reference to another key of the seed; Id is the id that key got, the seed runs that key first
public sealed record Ref<T>(string Key, Guid Id) where T : IManifestType;

// a file of a seed value: "$app:<path>" in the output folder of the host, any other path relative to the seed folder
public sealed record SeedFile(string Path);

// what a handler may read besides its value: the values of the keys it references
public sealed class SeedContext
{
    private readonly IReadOnlyDictionary<string, IManifestType> _values;

    internal SeedContext(IReadOnlyDictionary<string, IManifestType> values)
    {
        _values = values;
    }

    public T ValueOf<T>(Ref<T> reference) where T : IManifestType
    {
        return (T)_values[reference.Key];
    }
}

// a manifest type with its section and the call of its handler from the container of a scope
public abstract class SeedTypeRegistration
{
    public abstract string Section { get; }
    public abstract Type Type { get; }

    public abstract Task<Guid> HandleAsync(IServiceProvider services, IManifestType value, SeedContext context, CancellationToken cancellationToken);
}

public sealed class SeedTypeRegistration<TType> : SeedTypeRegistration where TType : IManifestType
{
    public override string Section { get; } = typeof(TType).GetCustomAttribute<ManifestTypeAttribute>()?.Section
        ?? throw new InvalidOperationException($"{typeof(TType).Name} has no [ManifestType]");

    public override Type Type => typeof(TType);

    public override Task<Guid> HandleAsync(IServiceProvider services, IManifestType value, SeedContext context, CancellationToken cancellationToken)
    {
        return services.GetRequiredService<IManifestDeclarationHandler<TType>>().HandleAsync((TType)value, context, cancellationToken);
    }
}

public static class SeedTypeServiceCollectionExtensions
{
    // a section of the manifest and the handler of its values
    public static IServiceCollection AddSeedType<TType, THandler>(this IServiceCollection services)
        where TType : IManifestType
        where THandler : class, IManifestDeclarationHandler<TType>
    {
        services.AddSingleton<SeedTypeRegistration>(new SeedTypeRegistration<TType>());
        services.AddScoped<IManifestDeclarationHandler<TType>, THandler>();
        return services;
    }
}
