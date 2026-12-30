using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;

namespace Dara.Modules.Identity.Application.Users.Commands.RegisterUser;

// called only by the administrator of the server (Dara.MigrationService --add-user), the api has no endpoint for it; the
// account and its main client are saved together; other clients register themselves with a code of the panel
// (RegisterClientCommand)
internal class RegisterUserCommandHandler : ICommandHandler<RegisterUserCommand, Guid>
{
    private readonly IUserRepository _userRepository;
    private readonly IClientRepository _clients;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IUserUniquenessChecker _uniquenessChecker;
    private readonly TimeProvider _timeProvider;

    public RegisterUserCommandHandler(IUserRepository userRepository, IClientRepository clients, IPasswordHasher passwordHasher, IUserUniquenessChecker uniquenessChecker, TimeProvider timeProvider)
    {
        _userRepository = userRepository;
        _clients = clients;
        _passwordHasher = passwordHasher;
        _uniquenessChecker = uniquenessChecker;
        _timeProvider = timeProvider;
    }

    public async Task<Guid> HandleAsync(RegisterUserCommand command)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var user = User.Register(command.Login, command.Email, command.Password, now, _passwordHasher, _uniquenessChecker);
        await _userRepository.AddAsync(user);

        await _clients.AddAsync(Client.CreateMain(user.Id, user.Login, now));

        return user.Id.Value;
    }
}
