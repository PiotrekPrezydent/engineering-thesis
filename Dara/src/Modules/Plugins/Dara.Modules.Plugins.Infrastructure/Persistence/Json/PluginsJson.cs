using System.Text.Json;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Common.Json;
using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;
using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.Infrastructure.Persistence.Json;

// the value objects of plugins with subtypes, only in columns; a name below is in stored rows, so it never changes
internal static class PluginsJson
{
    public static readonly JsonSerializerOptions Columns = JsonSubtypes.With(JsonColumnExtensions.DefaultOptions,
        // the json type the subtype describes
        JsonSubtypes.Of<TypeDescriptor>("kind",
            (typeof(StringType), "string"),
            (typeof(IntegerType), "integer"),
            (typeof(NumberType), "number"),
            (typeof(BooleanType), "boolean"),
            (typeof(ArrayType), "array"),
            (typeof(ObjectType), "object")),
        JsonSubtypes.Of<InstallationSetting>("kind",
            (typeof(DisableMethod), "disable_method"),
            (typeof(DefaultParameterValue), "default_parameter_value"),
            (typeof(FixedParameterValue), "fixed_parameter_value")));
}
