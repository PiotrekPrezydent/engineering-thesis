using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Domain.Types;

namespace Dara.Modules.Groups.UnitTests;

// a method of a plugin before an installation offers it
internal record SampleFunction(string Name, string Description, IReadOnlyList<ToolParameter> Parameters, TypeDescriptor? Returns);
