using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Application.Ports;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Domain.Clients;

namespace Dara.Modules.Identity.Application.Clients.Commands.IssueClientLoginCode;

// a new code replaces the previous one
internal class IssueClientLoginCodeCommandHandler : ICommandHandler<IssueClientLoginCodeCommand, ClientCode>
{
    private readonly IClientRepository _clients;
    private readonly IClientCodeFactory _codeFactory;
    private readonly IdentityOptions _options;
    private readonly TimeProvider _timeProvider;

    public IssueClientLoginCodeCommandHandler(IClientRepository clients, IClientCodeFactory codeFactory, IdentityOptions options, TimeProvider timeProvider)
    {
        _clients = clients;
        _codeFactory = codeFactory;
        _options = options;
        _timeProvider = timeProvider;
    }

    public async Task<ClientCode> HandleAsync(IssueClientLoginCodeCommand command)
    {
        var client = await _clients.GetAsync(command.UserId, command.ClientId);

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var lifetime = _options.ClientLoginCodeLifetime;
        var code = _codeFactory.Create();

        client.IssueLoginCode(code.Hash, now, lifetime);
        return new ClientCode(code.Code, now + lifetime);
    }
}
