namespace Dara.Modules.Groups.Application.Groups.Queries.Dtos;

// Kind is PluginHost or Basic; a run takes the tools of connected members only
public record GroupMemberDto(Guid MemberId, string Name, string Kind, bool IsRevoked, bool IsOwner, int ToolCount, bool IsConnected);
