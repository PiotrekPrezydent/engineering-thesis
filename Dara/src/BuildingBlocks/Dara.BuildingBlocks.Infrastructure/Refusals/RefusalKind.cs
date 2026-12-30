namespace Dara.BuildingBlocks.Infrastructure.Refusals;

// why a module refused, in words that say nothing about http
public enum RefusalKind
{
    Invalid,
    Forbidden,
    NotFound,
    Conflict,
    TooLarge,
    // another server answered with something the module cannot use
    BadDependency,
    DependencyUnavailable
}
