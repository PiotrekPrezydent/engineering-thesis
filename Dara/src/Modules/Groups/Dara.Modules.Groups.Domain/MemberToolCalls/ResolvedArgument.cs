namespace Dara.Modules.Groups.Domain.MemberToolCalls;

// the concrete json value of one argument, results of earlier calls already filled in
public record ResolvedArgument(string Name, string Json) : IValueObject;
