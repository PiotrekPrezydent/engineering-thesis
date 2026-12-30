using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.Members.Events;
using Dara.Modules.Groups.Domain.Members.Rules;
using Dara.Modules.Groups.Domain.Members.Tools;

namespace Dara.Modules.Groups.Domain.Members;

// a client as a member of groups, with the tools its installations offer now, projected from identity and plugins; the id is
// the id of the client
public class Member : Entity, IAggregateRoot
{
    public MemberId Id { get; private set; }

    // leads from the owner of a group to the agent configurations of the account; empty for a pending member
    public UserId UserId { get; private set; }

    public ClientKind Kind { get; private set; }

    public string Name { get; private set; }

    // the number of the event that gave the name, 0 for the name from the registration
    public long NameSequence { get; private set; }

    // a revoked client stays in its groups as history, but it does nothing there
    public bool IsRevoked { get; private set; }

    public IReadOnlyList<MemberInstallation> Installations => _installations.AsReadOnly();

    private List<MemberInstallation> _installations;

    // false until the client itself comes from identity, such a member is not ready for groups
    public bool IsRegistered => UserId.Value != Guid.Empty;

    // ef core fills the properties
#pragma warning disable CS8618
    private Member() { }
#pragma warning restore CS8618

    private Member(MemberId id, UserId userId, ClientKind kind, string name)
    {
        Id = id;
        UserId = userId;
        Kind = kind;
        Name = name;
        _installations = [];
    }

    public static Member Create(MemberId id, UserId userId, ClientKind kind, string name)
    {
        return new Member(id, userId, kind, name);
    }

    // an event about the client came before the client; only plugin hosts get tools, so it counts as one until it registers
    public static Member CreatePending(MemberId id)
    {
        return new Member(id, new UserId(Guid.Empty), ClientKind.PluginHost, "");
    }

    // a repeated event changes nothing, and a name that came earlier is newer than the one from the registration
    public void Register(UserId userId, ClientKind kind, string name)
    {
        if (IsRegistered)
            return;

        UserId = userId;
        Kind = kind;
        Name = Name.Length > 0 ? Name : name;
    }

    // events may come in another order than they happened, so an older name changes nothing
    public void Rename(long sequence, string name)
    {
        if (sequence < NameSequence)
            return;

        Name = name;
        NameSequence = sequence;
    }

    // its groups go to the successor and the runs that need it stop, each by its own command
    public void MarkRevoked(MemberId successorId)
    {
        if (IsRevoked)
            return;

        IsRevoked = true;
        _installations.Clear();

        AddDomainEvent(new MemberRevokedDomainEvent(Id, successorId));
    }

    // the whole state of one installation; false when it is not newer than the applied one or the client is revoked
    public bool ReplaceInstallationTools(InstallationId installationId, long sequence, IReadOnlyList<MemberTool> tools)
    {
        if (IsRevoked)
            return false;

        CheckRule(new ToolsRequirePluginHostRule(Kind, tools));

        var installation = _installations.FirstOrDefault(i => i.Id == installationId);
        if (installation is not null)
            return installation.Apply(sequence, tools);

        _installations.Add(MemberInstallation.Create(installationId, sequence, tools));
        return true;
    }
}
