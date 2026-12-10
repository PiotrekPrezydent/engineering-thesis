namespace Dara.Modules.Groups.Domain.Members.Tools;

// a tool of a run; two installations can have the same Class.Method, so the method key alone is not enough
public record ToolId(InstallationId InstallationId, string MethodKey) : IValueObject;
