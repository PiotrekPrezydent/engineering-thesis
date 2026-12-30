using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dara.Clients.Sdk.Plugins.Execution.Invocation;

// json of the values of plugin functions as the server reads its types (ParameterTypeReader): an enum is text with its
// name both ways (a number would not pass the check of the result), TimeOnly also as HH:mm; letters stay
// letters instead of \u codes, because a result goes into the answer people read
internal static class PluginJson
{
    public static readonly JsonSerializerOptions Options = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new TimeOnlyConverter());
        return options;
    }

    // HH:mm, HH:mm:ss and HH:mm:ss.FFFFFFF in, HH:mm:ss.FFFFFFF out
    private sealed class TimeOnlyConverter : JsonConverter<TimeOnly>
    {
        private static readonly string[] Formats = ["HH:mm", "HH:mm:ss", "HH:mm:ss.FFFFFFF"];

        public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var text = reader.GetString();
            if (text is not null && TimeOnly.TryParseExact(text, Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
                return time;

            throw new JsonException($"{text} is not a time (HH:mm or HH:mm:ss)");
        }

        public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture));
        }
    }
}
