using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Dara.Contracts.Plugins.Requests;

namespace Dara.Api.Extensions;

// the json body of a request keeps its contract: a field the contract does not mark as nullable must be there and must
// not be null, and a list holds no null; otherwise the request is 400 before the endpoint runs. A nullable field may be
// left out. Only the types of requests: the answers and the notifications of the host are not checked
public static class RequestBodyExtensions
{
    private static readonly Assembly Contracts = typeof(ChangeDocumentationRequest).Assembly;

    // written by hand in the file of a documentation, so a text or a list may be missing; the endpoint puts empty ones
    private static readonly HashSet<Type> MayMissFields = [typeof(MethodDocumentationRequest), typeof(ParameterDocumentationRequest)];

    public static WebApplicationBuilder AddDaraRequestBodies(this WebApplicationBuilder builder)
    {
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            var json = options.SerializerOptions;
            json.RespectNullableAnnotations = true;
            json.TypeInfoResolver = (json.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver()).WithAddedModifier(ApplyContract);
        });

        // in every environment a bad request is an exception, so DomainExceptionHandler gives it a code; by default only
        // Development throws and the others answer with a bare status
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

        return builder;
    }

    private static void ApplyContract(JsonTypeInfo type)
    {
        if (type.Kind != JsonTypeInfoKind.Object)
            return;

        var isRequest = type.Type.Assembly == Contracts && type.Type.Name.EndsWith("Request", StringComparison.Ordinal);
        if (isRequest)
            RefuseNullsInLists(type);

        foreach (var field in type.Properties)
        {
            if (isRequest && !MayMissFields.Contains(type.Type))
                field.IsRequired = IsNotNullable(field);
            else if (!field.PropertyType.IsValueType)
                field.IsGetNullable = field.IsSetNullable = true;
        }
    }

    private static bool IsNotNullable(JsonPropertyInfo field)
    {
        return field.PropertyType.IsValueType ? Nullable.GetUnderlyingType(field.PropertyType) is null : !field.IsSetNullable;
    }

    // the serializer does not check the annotations of the items
    private static void RefuseNullsInLists(JsonTypeInfo type)
    {
        var lists = type.Properties
            .Where(p => p.Get is not null && p.PropertyType != typeof(string) && typeof(IEnumerable).IsAssignableFrom(p.PropertyType))
            .ToList();
        if (lists.Count == 0)
            return;

        type.OnDeserialized = request =>
        {
            foreach (var list in lists)
            {
                if (list.Get!(request) is IEnumerable items && items.Cast<object?>().Any(item => item is null))
                    throw new JsonException($"the list '{list.Name}' holds a null");
            }
        };
    }
}
