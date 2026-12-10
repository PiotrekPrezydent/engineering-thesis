namespace Dara.BuildingBlocks.Application.AccessControl;

// a name of one action, e.g. get_group; the access schema says on which resource it is defined
public sealed record Permission(string Name);
