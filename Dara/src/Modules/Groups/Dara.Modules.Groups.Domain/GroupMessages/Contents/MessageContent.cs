using System.Text.Json.Serialization;

namespace Dara.Modules.Groups.Domain.GroupMessages.Contents;

// the whole group reads messages, so plans and results stay in the run and the tool call and a message has only their ids
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(TextContent), "text")]
[JsonDerivedType(typeof(MemberJoined), "member_joined")]
[JsonDerivedType(typeof(MemberLeft), "member_left")]
[JsonDerivedType(typeof(MemberRemoved), "member_removed")]
[JsonDerivedType(typeof(PlanProposed), "plan_proposed")]
[JsonDerivedType(typeof(ToolCallEnded), "tool_call_ended")]
[JsonDerivedType(typeof(RunEnded), "run_ended")]
public abstract record MessageContent : IValueObject;
