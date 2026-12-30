using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users.ClientRegistrationCodes;
using Dara.Modules.Identity.Domain.Users.Events;
using Dara.Modules.Identity.Domain.Users.Passwords;
using Dara.Modules.Identity.Domain.Users.Rules;

namespace Dara.Modules.Identity.Domain.Users;

// the account: its id is the user id that other modules know; the password is kept only as a slow salted hash; it is
// never the caller of Authorization: its clients are (Client, the main client too), related to it by tuples; the
// account keeps the open registration codes, because a code says which account a new client joins
public class User : Entity, IAggregateRoot
{
    private readonly List<ClientRegistrationCode> _clientRegistrationCodes = new();

    public UserId Id { get; private set; }

    public string Login { get; private set; }
    public string Email { get; private set; }
    public string NormalizedEmail { get; private set; }
    public string PasswordHash { get; private set; }
    public DateTime RegisteredAt { get; private set; }

    // the last sign-in of the panel. Nothing reads it, but it must stay: it writes the row of the account, so its concurrency
    // token refuses a sign-in with the old password at the moment of its change, and a change that did not see the sign-in
    public DateTime? LastSignedInAt { get; private set; }

    // open codes only: a used code is removed at once, an expired one when the next code is created or by the
    // cleanup in the background
    public IReadOnlyList<ClientRegistrationCode> ClientRegistrationCodes => _clientRegistrationCodes.AsReadOnly();

    // ef core fills the properties
#pragma warning disable CS8618
    private User() { }
#pragma warning restore CS8618

    private User(string login, string email, string passwordHash, DateTime registeredAt)
    {
        Id = new UserId(Guid.NewGuid());
        Login = login;
        Email = email;
        NormalizedEmail = NormalizeEmail(email);
        PasswordHash = passwordHash;
        RegisteredAt = registeredAt;
    }

    // the application picks the id of the main client first and creates the client in the same unit of work
    // (Client.CreateMain), so an account never exists without it
    public static User Register(string login, string email, string password, ClientId mainClientId, DateTime now, IPasswordHasher hasher, IUserUniquenessChecker checker)
    {
        var normalizedLogin = NormalizeLogin(login);
        var trimmedEmail = (email ?? string.Empty).Trim();

        // format first, so the uniqueness checks never query with an invalid value
        CheckRules(
            new LoginMustHaveValidFormatRule(normalizedLogin),
            new EmailMustHaveValidFormatRule(trimmedEmail),
            new PasswordMustMeetPolicyRule(password),
            new LoginMustBeUniqueRule(normalizedLogin, checker),
            new EmailMustBeUniqueRule(NormalizeEmail(trimmedEmail), checker));

        var user = new User(normalizedLogin, trimmedEmail, hasher.Hash(password), now);
        user.AddDomainEvent(new UserRegisteredDomainEvent(user.Id, mainClientId));
        return user;
    }

    // a refused sign-in changes nothing; a hash made with older settings of the hasher is replaced by a new one
    public PasswordCheck SignIn(string password, IPasswordHasher hasher, DateTime now)
    {
        var check = hasher.Verify(PasswordHash, password);
        if (check == PasswordCheck.Failed)
            return check;

        LastSignedInAt = now;
        if (check == PasswordCheck.SuccessRehashNeeded)
            PasswordHash = hasher.Hash(password);

        return check;
    }

    // the current password first, then the format, so the uniqueness check never queries with an invalid value; the
    // same e-mail again (any case) is no change of owner, so it is not "taken"
    public void ChangeEmail(string newEmail, string currentPassword, IPasswordHasher hasher, IUserUniquenessChecker checker)
    {
        var trimmedEmail = (newEmail ?? string.Empty).Trim();
        var normalizedEmail = NormalizeEmail(trimmedEmail);

        CheckRule(new CurrentPasswordMustMatchRule(PasswordHash, currentPassword, hasher));
        CheckRule(new EmailMustHaveValidFormatRule(trimmedEmail));
        if (normalizedEmail != NormalizedEmail)
            CheckRule(new EmailMustBeUniqueRule(normalizedEmail, checker));

        Email = trimmedEmail;
        NormalizedEmail = normalizedEmail;
    }

    // the application ends the other panel sign-ins of the account in the same unit of work
    public void ChangePassword(string currentPassword, string newPassword, IPasswordHasher hasher)
    {
        CheckRule(new CurrentPasswordMustMatchRule(PasswordHash, currentPassword, hasher));
        CheckRule(new PasswordMustMeetPolicyRule(newPassword));

        PasswordHash = hasher.Hash(newPassword);
    }

    // the panel shows the code once; the app of a new client registers itself with it, so the client never needs the
    // user id; several codes may be open at once, expired ones are removed here
    public ClientRegistrationCode CreateClientRegistrationCode(string codeHash, DateTime now, TimeSpan lifetime)
    {
        RemoveExpiredClientRegistrationCodes(now);

        var code = ClientRegistrationCode.Create(codeHash, now, lifetime);
        _clientRegistrationCodes.Add(code);
        return code;
    }

    public void RemoveExpiredClientRegistrationCodes(DateTime now)
    {
        _clientRegistrationCodes.RemoveAll(c => c.IsExpired(now));
    }

    // uses up the code; false when it is unknown, used or expired (a result, not an exception, like every refused
    // sign-in); the application registers the new client (Client.Register) and starts its session in the same unit
    // of work, so a code is used once
    public bool UseClientRegistrationCode(string registrationCodeHash, DateTime now)
    {
        var code = _clientRegistrationCodes.FirstOrDefault(c => CodeHash.AreEqual(c.Hash, registrationCodeHash));
        if (code is null || code.IsExpired(now))
            return false;

        _clientRegistrationCodes.Remove(code);
        return true;
    }

    public static string NormalizeLogin(string? login)
    {
        return (login ?? string.Empty).Trim().ToLowerInvariant();
    }

    public static string NormalizeEmail(string? email)
    {
        return (email ?? string.Empty).Trim().ToUpperInvariant();
    }

    // the user does not exist yet when its rules are checked, so the instance method of Entity does not fit
    private static void CheckRules(params IBusinessRule[] rules)
    {
        foreach (var rule in rules)
        {
            if (rule.IsBroken())
                throw new BusinessRuleValidationException(rule);
        }
    }
}
