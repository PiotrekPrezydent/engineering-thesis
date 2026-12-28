using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.UserSessions;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;

namespace Dara.Modules.Identity.Application.Users.Commands.RegisterUser;

// called only by the administrator of the server (Dara.MigrationService --add-user), the api has no endpoint for it; the
// account, its main client and the session of the panel are saved together; other clients register themselves with a
// code of the panel (RegisterClientCommand)
public class RegisterUserCommandHandler : ICommandHandler<RegisterUserCommand, Guid>
{
    private readonly IUserRepository _userRepository;
    private readonly IClientRepository _clients;
    private readonly IUserSessionRepository _sessions;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IUserUniquenessChecker _uniquenessChecker;
    private readonly TimeProvider _timeProvider;

    public RegisterUserCommandHandler(IUserRepository userRepository, IClientRepository clients, IUserSessionRepository sessions, IPasswordHasher passwordHasher, IUserUniquenessChecker uniquenessChecker, TimeProvider timeProvider)
    {
        _userRepository = userRepository;
        _clients = clients;
        _sessions = sessions;
        _passwordHasher = passwordHasher;
        _uniquenessChecker = uniquenessChecker;
        _timeProvider = timeProvider;
    }

    public async Task<Guid> HandleAsync(RegisterUserCommand command)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var mainClientId = new ClientId(Guid.NewGuid());

        var user = User.Register(command.Login, command.Email, command.Password, mainClientId, now, _passwordHasher, _uniquenessChecker);
        await _userRepository.AddAsync(user);

        await _clients.AddAsync(Client.CreateMain(mainClientId, user.Id, user.Login, now));
        await _sessions.AddAsync(UserSession.StartPanel(mainClientId, user.Id, now));

        return user.Id.Value;
    }
}
