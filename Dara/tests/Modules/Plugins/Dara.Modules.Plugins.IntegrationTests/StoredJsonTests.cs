using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;
using Dara.Modules.Plugins.Domain.Types;
using Dara.Modules.Plugins.Infrastructure.Persistence.Json;

namespace Dara.Modules.Plugins.IntegrationTests;

// a stored value object with subtypes is read by the name of its subtype, so another name makes the old rows unreadable
public class StoredJsonTests
{
    [Theory]
    [InlineData(typeof(InstallationSetting), """
        DefaultParameterValue=default_parameter_value DisableMethod=disable_method FixedParameterValue=fixed_parameter_value
        """)]
    [InlineData(typeof(TypeDescriptor), """
        ArrayType=array BooleanType=boolean IntegerType=integer NumberType=number ObjectType=object StringType=string
        """)]
    public void EverySubtypeKeepsItsName(Type type, string names)
    {
        var subtypes = type.Assembly.GetTypes().Where(t => t.IsSubclassOf(type) && !t.IsAbstract).Select(t => t.Name).Order(StringComparer.Ordinal);
        var expected = names.Split([' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var stored = PluginsJson.Columns.GetTypeInfo(type).PolymorphismOptions!;

        Assert.Equal(subtypes, expected.Select(e => e.Split('=')[0]));
        Assert.Equal("kind", stored.TypeDiscriminatorPropertyName);
        Assert.Equal(expected, stored.DerivedTypes.Select(d => $"{d.DerivedType.Name}={d.TypeDiscriminator}").Order(StringComparer.Ordinal));
    }
}
