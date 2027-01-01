using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Members;

// names of devices need not be unique, so a name that another known member has is shown with the start of the id of its
// member: Phone 1 #3f2a91c4; without it the author could approve a step for a device taken for another one
internal sealed class MemberNames
{
    private const int MarkLength = 8;
    private readonly ILookup<string, MemberId> _byName;

    public MemberNames(IEnumerable<(MemberId Id, string Name)> known)
    {
        _byName = known.ToLookup(m => m.Name, m => m.Id, StringComparer.OrdinalIgnoreCase);
    }

    public string Shown(MemberId id, string name)
    {
        return name.Length > 0 && _byName[name].Any(other => other != id) ? $"{name} #{id.Value.ToString("N")[..MarkLength]}" : name;
    }
}
