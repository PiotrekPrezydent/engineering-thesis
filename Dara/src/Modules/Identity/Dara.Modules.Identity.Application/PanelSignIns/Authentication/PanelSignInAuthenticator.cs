using Dara.BuildingBlocks.Application.DataAccess;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Domain.PanelSignIns;

namespace Dara.Modules.Identity.Application.PanelSignIns.Authentication;

// the sign-in of the panel cookie to the account and its main client, for the authentication handler of the host; it saves
// the moved idle lifetime itself, because it runs outside the command pipeline and its unit of work
public class PanelSignInAuthenticator
{
    private readonly IPanelSignInRepository _signIns;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IdentityOptions _options;
    private readonly TimeProvider _timeProvider;

    public PanelSignInAuthenticator(IPanelSignInRepository signIns, IUnitOfWork unitOfWork, IdentityOptions options, TimeProvider timeProvider)
    {
        _signIns = signIns;
        _unitOfWork = unitOfWork;
        _options = options;
        _timeProvider = timeProvider;
    }

    public async Task<PanelSignInResult?> AuthenticateAsync(Guid panelSignInId)
    {
        var signIn = await _signIns.FindByIdAsync(new PanelSignInId(panelSignInId));
        if (signIn == null || !signIn.Use(_timeProvider.GetUtcNow().UtcDateTime, _options.PanelSignInIdleLifetime, _options.PanelSignInUseInterval))
            return null;

        // nothing to write when the use came sooner than the interval
        await _unitOfWork.CommitAsync();
        return new PanelSignInResult(signIn.UserId.Value, signIn.MainClientId.Value);
    }
}
