using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Common.Json;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Dara.Modules.Groups.Domain.Types;

namespace Dara.Modules.Groups.Infrastructure.Persistence.Json;

// the value objects of groups with subtypes; a name below is in stored rows and waiting messages, so it never changes
internal static class GroupsJson
{
    private static readonly Action<JsonTypeInfo>[] Subtypes =
    [
        // the json type the subtype describes, the same names as in plugins
        JsonSubtypes.Of<TypeDescriptor>("kind",
            (typeof(StringType), "string"),
            (typeof(IntegerType), "integer"),
            (typeof(NumberType), "number"),
            (typeof(BooleanType), "boolean"),
            (typeof(ArrayType), "array"),
            (typeof(ObjectType), "object")),
        JsonSubtypes.Of<ArgumentSource>("source",
            (typeof(LiteralSource), "literal"),
            (typeof(CallResultSource), "result"),
            (typeof(TemplateSource), "template")),
        JsonSubtypes.Of<MessageAuthor>("kind",
            (typeof(MemberAuthor), "member"),
            (typeof(AgentAuthor), "agent"),
            (typeof(ServerAuthor), "server")),
        JsonSubtypes.Of<MessageContent>("kind",
            (typeof(TextContent), "text"),
            (typeof(MemberJoined), "member_joined"),
            (typeof(MemberLeft), "member_left"),
            (typeof(MemberRemoved), "member_removed"),
            (typeof(PlanProposed), "plan_proposed"),
            (typeof(ToolCallEnded), "tool_call_ended"),
            (typeof(RunEnded), "run_ended"))
    ];

    public static readonly JsonSerializerOptions Columns = JsonSubtypes.With(JsonColumnExtensions.DefaultOptions, Subtypes);

    // events and internal commands with an author or a content of a message
    public static readonly JsonSerializerOptions Messages = JsonSubtypes.With(JsonSerializerOptions.Default, Subtypes);
}
