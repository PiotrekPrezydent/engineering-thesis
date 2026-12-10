using System.Text.Json.Serialization;

namespace Dara.Modules.Groups.Domain.GroupMessages.Authors;

// the kind is written to json, because events and internal commands with an author wait in a queue
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(MemberAuthor), "member")]
[JsonDerivedType(typeof(AgentAuthor), "agent")]
[JsonDerivedType(typeof(ServerAuthor), "server")]
public abstract record MessageAuthor : IValueObject;
