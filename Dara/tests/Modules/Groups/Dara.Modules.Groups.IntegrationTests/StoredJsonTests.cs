using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Dara.Modules.Groups.Domain.Types;
using Dara.Modules.Groups.Infrastructure.Persistence.Json;

namespace Dara.Modules.Groups.IntegrationTests;

// a stored value object with subtypes is read by the name of its subtype, so another name makes the old rows unreadable
public class StoredJsonTests
{
    [Theory]
    [InlineData(typeof(MessageAuthor), "kind", "AgentAuthor=agent MemberAuthor=member ServerAuthor=server")]
    [InlineData(typeof(MessageContent), "kind", """
        MemberJoined=member_joined MemberLeft=member_left MemberRemoved=member_removed PlanProposed=plan_proposed
        RunEnded=run_ended TextContent=text ToolCallEnded=tool_call_ended
        """)]
    [InlineData(typeof(ArgumentSource), "source", "CallResultSource=result LiteralSource=literal TemplateSource=template")]
    [InlineData(typeof(TypeDescriptor), "kind", """
        ArrayType=array BooleanType=boolean IntegerType=integer NumberType=number ObjectType=object StringType=string
        """)]
    public void EverySubtypeKeepsItsName(Type type, string discriminator, string names)
    {
        var subtypes = type.Assembly.GetTypes().Where(t => t.IsSubclassOf(type)).Select(t => t.Name).Order(StringComparer.Ordinal);
        var expected = names.Split([' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(subtypes, expected.Select(e => e.Split('=')[0]));
        foreach (var options in new[] { GroupsJson.Columns, GroupsJson.Messages })
        {
            var stored = options.GetTypeInfo(type).PolymorphismOptions!;

            Assert.Equal(discriminator, stored.TypeDiscriminatorPropertyName);
            Assert.Equal(expected, stored.DerivedTypes.Select(d => $"{d.DerivedType.Name}={d.TypeDiscriminator}").Order(StringComparer.Ordinal));
        }
    }
}
