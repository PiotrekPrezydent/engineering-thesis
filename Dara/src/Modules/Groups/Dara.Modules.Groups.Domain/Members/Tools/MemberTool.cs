using Dara.Modules.Groups.Domain.Types;

namespace Dara.Modules.Groups.Domain.Members.Tools;

// a method of an installed plugin the member offers now, its installation holds it; returns is null for a method without a
// result
public record MemberTool(string MethodKey, string Description, IReadOnlyList<ToolParameter> Parameters, TypeDescriptor? Returns) : IValueObject
{
    // Class.Method, the same text people and the model see
    public string Name => MethodKey;
}
