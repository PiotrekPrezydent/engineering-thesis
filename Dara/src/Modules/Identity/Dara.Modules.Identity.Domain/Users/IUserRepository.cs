namespace Dara.Modules.Identity.Domain.Users;

public interface IUserRepository : IRepository
{
    public Task AddAsync(User user);

    public Task<User> GetByIdAsync(UserId id);

    // the account whose open registration code has this hash
    public Task<User?> FindByClientRegistrationCodeHashAsync(string codeHash);

    // at most limit accounts with a registration code that expired
    public Task<IReadOnlyList<User>> GetWithExpiredClientRegistrationCodesAsync(DateTime now, int limit);

    // the login is normalized by the repository, null when no account has it
    public Task<User?> FindByLoginAsync(string login);
}
