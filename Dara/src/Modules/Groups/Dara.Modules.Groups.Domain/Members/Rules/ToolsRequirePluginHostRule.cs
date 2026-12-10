using Dara.Modules.Groups.Domain.Members.Tools;

namespace Dara.Modules.Groups.Domain.Members.Rules;

// plugins installs only on plugin hosts, so tools of another client are its error
public class ToolsRequirePluginHostRule : IBusinessRule
{
    private readonly ClientKind _kind;
    private readonly IReadOnlyList<MemberTool> _tools;

    public ToolsRequirePluginHostRule(ClientKind kind, IReadOnlyList<MemberTool> tools)
    {
        _kind = kind;
        _tools = tools;
    }

    public string Message => $"A client of kind {_kind} cannot have tools";

    public bool IsBroken()
    {
        return _kind != ClientKind.PluginHost && _tools.Count > 0;
    }
}
