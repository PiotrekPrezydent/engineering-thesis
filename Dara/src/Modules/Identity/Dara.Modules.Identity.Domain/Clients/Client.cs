using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Identity.Domain.Clients.Events;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Clients.LoginCodes;
using Dara.Modules.Identity.Domain.Clients.Rules;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Domain.Clients;

// the caller, acting for an account: an app signed in with it (the CLI on a computer, the phone app) or the account
// panel, the main client of the account; it belongs to one account for good, so a change of one client never loads the
// account or its other clients; a revoked client takes no change at all
public class Client : Entity, IAggregateRoot
{
    public ClientId Id { get; private set; }
    public UserId UserId { get; private set; }
    public ClientKind Kind { get; private set; }
    // one per account, created with it
    public bool IsMain { get; private set; }
    public string Name { get; private set; }
    public ClientDeviceType DeviceType { get; private set; }
    // the open code of the panel, null when none was issued or it was used
    public ClientLoginCode? LoginCode { get; private set; }
    public DateTime RegisteredAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }

    public bool IsRevoked => RevokedAt != null;

    // ef core fills the properties
#pragma warning disable CS8618
    private Client() { }
#pragma warning restore CS8618

    private Client(ClientId id, UserId userId, ClientKind kind, bool isMain, string name, ClientDeviceType deviceType, DateTime now)
    {
        Id = id;
        UserId = userId;
        Kind = kind;
        IsMain = isMain;
        Name = name;
        DeviceType = deviceType;
        RegisteredAt = now;

        AddDomainEvent(new ClientRegisteredDomainEvent(userId, id, kind, name, deviceType, isMain));
    }

    // the application has used up the registration code of the account in the same unit of work; an empty name gets
    // the label of the device type with a number from the count of the clients of this type in the account (revoked ones
    // too, so a default name is not reused; two parallel registrations may get the same number, names need not be
    // unique)
    public static Client Register(UserId userId, ClientKind kind, ClientDeviceType deviceType, string? name, int sameTypeCount, DateTime now)
    {
        var clientName = string.IsNullOrWhiteSpace(name) ? ClientDeviceTypeLabels.DefaultName(deviceType, sameTypeCount) : name.Trim();
        CheckStaticRule(new ClientNameMustBeValidRule(clientName));

        return new Client(new ClientId(Guid.NewGuid()), userId, kind, isMain: false, clientName, deviceType, now);
    }

    // created with the account, in the same unit of work; the account already knows the id. The name is the login of the
    // account, neither of them changes
    public static Client CreateMain(ClientId mainClientId, UserId userId, string login, DateTime now)
    {
        return new Client(mainClientId, userId, ClientKind.Basic, isMain: true, login, ClientDeviceType.Other, now);
    }

    // a client of another account looks to the caller like an unknown one or breaks this rule
    public void EnsureOwnedBy(UserId userId)
    {
        CheckRule(new ClientMustBelongToUserRule(UserId == userId));
    }

    // for a copy of the app of an existing client, e.g. on another computer; a new code replaces the previous one
    public ClientLoginCode IssueLoginCode(string codeHash, DateTime now, TimeSpan lifetime)
    {
        EnsureCanChange();

        LoginCode = ClientLoginCode.Create(codeHash, now, lifetime);
        return LoginCode;
    }

    public bool HasLoginCode(string codeHash)
    {
        return LoginCode is not null && CodeHash.AreEqual(LoginCode.Hash, codeHash);
    }

    // uses up the code; false when it is not the open code or it expired; the application then signs
    // in the session of this client in the same unit of work
    public bool ConsumeLoginCode(string codeHash, DateTime now)
    {
        EnsureCanChange();

        if (!HasLoginCode(codeHash) || LoginCode!.IsExpired(now))
            return false;

        LoginCode = null;
        return true;
    }

    // nobody can use it any more; a client without an expired code stays as it is
    public void RemoveExpiredLoginCode(DateTime now)
    {
        if (LoginCode is not null && LoginCode.IsExpired(now))
            LoginCode = null;
    }

    // the same name again is no change
    public void Rename(string name)
    {
        EnsureCanChange();
        CheckRule(new ClientNameMustBeValidRule(name));

        var newName = name.Trim();
        if (newName == Name)
            return;

        Name = newName;
        AddDomainEvent(new ClientRenamedDomainEvent(UserId, Id, newName));
    }

    // the application ends the session of the client in the same unit of work
    public void Revoke(DateTime now)
    {
        EnsureCanChange();

        RevokedAt = now;
        LoginCode = null;
        AddDomainEvent(new ClientRevokedDomainEvent(UserId, Id, Kind));
    }

    private void EnsureCanChange()
    {
        CheckRule(new ClientMustNotBeMainRule(IsMain));
        CheckRule(new ClientMustNotBeRevokedRule(IsRevoked));
    }

    // the client does not exist yet when its name is checked, so the instance method of Entity does not fit
    private static void CheckStaticRule(IBusinessRule rule)
    {
        if (rule.IsBroken())
            throw new BusinessRuleValidationException(rule);
    }
}
