using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.Members.Tools;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Groups.Application.Members.InternalCommands.ReplaceMemberTools;

// a state not newer than the applied one changes nothing, an empty list removes the tools of this installation only; the
// tools may come before the client itself
internal class ReplaceMemberToolsCommandHandler : ICommandHandler<ReplaceMemberToolsCommand>
{
    private readonly IMemberRepository _members;
    private readonly ILogger<ReplaceMemberToolsCommandHandler> _logger;

    public ReplaceMemberToolsCommandHandler(IMemberRepository members, ILogger<ReplaceMemberToolsCommandHandler> logger)
    {
        _members = members;
        _logger = logger;
    }

    public async Task HandleAsync(ReplaceMemberToolsCommand command)
    {
        var member = await _members.GetOrAddPendingAsync(new MemberId(command.MemberId));
        var tools = command.Tools.Select(ToolDtoMapper.ToTool).ToList();

        if (!member.ReplaceInstallationTools(new InstallationId(command.InstallationId), command.SourceSequence, tools))
        {
            // an older state after a newer one is the usual order of events, not an error
            _logger.LogDebug("Tools of installation {InstallationId} with sequence {SourceSequence} skipped for member {MemberId}",
                command.InstallationId, command.SourceSequence, command.MemberId);
        }
    }
}
