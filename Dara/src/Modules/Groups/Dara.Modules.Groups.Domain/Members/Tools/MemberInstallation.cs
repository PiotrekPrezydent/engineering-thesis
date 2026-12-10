namespace Dara.Modules.Groups.Domain.Members.Tools;

// one plugin installation of the member; it stays with no tools after an uninstall, so a late older state cannot bring them
// back
public class MemberInstallation : Entity
{
    public InstallationId Id { get; private set; }

    // the number of the last applied state
    public long Sequence { get; private set; }

    public IReadOnlyList<MemberTool> Tools { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private MemberInstallation() { }
#pragma warning restore CS8618

    private MemberInstallation(InstallationId id, long sequence, IReadOnlyList<MemberTool> tools)
    {
        Id = id;
        Sequence = sequence;
        Tools = tools.ToList();
    }

    internal static MemberInstallation Create(InstallationId id, long sequence, IReadOnlyList<MemberTool> tools)
    {
        return new MemberInstallation(id, sequence, tools);
    }

    // false for a state that is not newer, events can come twice and in any order
    internal bool Apply(long sequence, IReadOnlyList<MemberTool> tools)
    {
        if (sequence <= Sequence)
            return false;

        Sequence = sequence;
        Tools = tools.ToList();
        return true;
    }
}
