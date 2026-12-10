namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// a kind of object the access is about, e.g. group; the name is unique among all modules
public sealed record Resource(string Name)
{
    public ResourceRef Ref(Guid id) => new(this, id);
}

// one object, e.g. group:{id}
public sealed record ResourceRef(Resource Resource, Guid Id)
{
    public override string ToString() => $"{Resource.Name}:{Id}";
}
