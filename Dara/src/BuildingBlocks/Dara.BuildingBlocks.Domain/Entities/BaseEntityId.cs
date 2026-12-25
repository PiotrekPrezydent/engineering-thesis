namespace Dara.BuildingBlocks.Domain.Entities;

public abstract record BaseEntityId(Guid Value) : IEntityId, IComparable<BaseEntityId>
{
    public static implicit operator Guid(BaseEntityId id) => id.Value;
    
    // the order of ids in pages of queries, a relational provider compares the column instead
    public int CompareTo(BaseEntityId? other) => other is null ? 1 : Value.CompareTo(other.Value);

    public bool Match(Guid guid) => Value == guid;

    public bool MatchAny(IEnumerable<Guid> guids) => guids.Any(guid => Value == guid);
    
}
