#nullable enable

namespace Dara.Analyzers.BuilderClass.Models;

public record TypePlacementInfo(
    TypeData Data,
    TypePlacementInfo? ParentInfo,
    int GenericParameterIndex = -1
)
{
    public bool IsGenericParameter => GenericParameterIndex != -1;
    public bool IsRoot => ParentInfo is null;
}
