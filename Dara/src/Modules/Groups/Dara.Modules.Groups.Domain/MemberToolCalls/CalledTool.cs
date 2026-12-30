using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Domain.Types;

namespace Dara.Modules.Groups.Domain.MemberToolCalls;

// the method to run and the type its result must have, frozen with the call; returns is null for a method without a result
public record CalledTool(InstallationId InstallationId, string MethodKey, TypeDescriptor? Returns) : IValueObject;
