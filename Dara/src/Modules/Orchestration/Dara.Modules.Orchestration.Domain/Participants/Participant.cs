using Dara.BuildingBlocks.Domain;
using Dara.Modules.Orchestration.Domain.Participants.Events;

namespace Dara.Modules.Orchestration.Domain.Participants;

// a client as a member of groups, with the tools its installations offer now, projected from identity and plugins
public class Participant : Entity, IAggregateRoot
{
    public ParticipantId Id { get; private set; }

    public string Name { get; private set; }

    // a revoked client never takes part in a run
    public bool IsRevoked { get; private set; }

    public IReadOnlyList<ParticipantTool> Tools => _tools.AsReadOnly();

    private List<ParticipantTool> _tools;

    // last applied version per installation, stays when its tools are gone
    public IReadOnlyList<AppliedVersion> AppliedVersions => _appliedVersions.AsReadOnly();

    private List<AppliedVersion> _appliedVersions;

#pragma warning disable CS8618
    private Participant()
    {
    }
#pragma warning restore CS8618

    private Participant(ParticipantId id, string name)
    {
        Id = id;
        Name = name;
        _tools = new();
        _appliedVersions = new();
    }

    public static Participant Create(ParticipantId id, string name)
    {
        return new Participant(id, name);
    }

    // a placeholder for tools that came before the client; the event of the client fills it in
    public static Participant CreateDefault(ParticipantId id)
    {
        return new Participant(id, "DEFAULT-NAME");
    }

    public void MarkRevoked()
    {
        IsRevoked = true;
    }

    public void UpdateName(string name)
    {
        Name = name;
    }

    // the whole state of one installation; false when it is not newer than the one already applied
    public bool ReplaceInstallationTools(InstallationId installationId, int version, IReadOnlyList<ParticipantTool> tools)
    {
        if (tools.Any(t => t.InstallationId != installationId))
            throw new ArgumentException("every tool must belong to the replaced installation", nameof(tools));

        var applied = _appliedVersions.FirstOrDefault(v => v.InstallationId == installationId);
        if (applied is not null && applied.Version >= version)
            return false;

        // tools of other installations are never touched
        var incomingIds = tools.Select(t => t.Id).ToHashSet();
        var removed = _tools.Where(t => t.InstallationId == installationId && !incomingIds.Contains(t.Id)).Select(t => t.Id).ToList();
        _tools.RemoveAll(t => t.InstallationId == installationId && !incomingIds.Contains(t.Id));

        var added = new List<ToolId>();
        foreach (var tool in tools)
        {
            var kept = _tools.FirstOrDefault(t => t.Id == tool.Id);
            if (kept is null)
            {
                _tools.Add(tool);
                added.Add(tool.Id);
            }
            else
                kept.UpdateFrom(tool);
        }

        if (added.Count > 0 || removed.Count > 0)
            AddDomainEvent(new ParticipantToolsChangedDomainEvent(Id, installationId, added, removed));

        // a new list, so a json column sees the change
        _appliedVersions = _appliedVersions
            .Where(v => v.InstallationId != installationId)
            .Append(new AppliedVersion(installationId, version))
            .ToList();

        return true;
    }

    public ParticipantSnapshot ToSnapshot()
    {
        return new ParticipantSnapshot(Id, Name);
    }

    public IReadOnlyList<ParticipantToolSnapshot> ToToolSnapshots()
    {
        return _tools.Select(t => t.ToSnapshot(Id)).ToList();
    }
}
