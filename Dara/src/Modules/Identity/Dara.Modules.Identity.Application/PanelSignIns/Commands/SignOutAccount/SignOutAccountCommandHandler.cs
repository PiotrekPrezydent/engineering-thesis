using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Domain.PanelSignIns;

namespace Dara.Modules.Identity.Application.PanelSignIns.Commands.SignOutAccount;

// a sign-in of another account or an unknown one is left as it is; a repeated sign-out changes nothing
internal class SignOutAccountCommandHandler : ICommandHandler<SignOutAccountCommand>
{
    private readonly IPanelSignInRepository _signIns;
    private readonly TimeProvider _timeProvider;

    public SignOutAccountCommandHandler(IPanelSignInRepository signIns, TimeProvider timeProvider)
    {
        _signIns = signIns;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(SignOutAccountCommand command)
    {
        var signIn = await _signIns.FindByIdAsync(new PanelSignInId(command.PanelSignInId));
        if (signIn == null || signIn.UserId.Value != command.UserId)
            return;

        signIn.SignOut(_timeProvider.GetUtcNow().UtcDateTime);
    }
}
