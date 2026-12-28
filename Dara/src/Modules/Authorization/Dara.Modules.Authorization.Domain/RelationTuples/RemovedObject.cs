namespace Dara.Modules.Authorization.Domain.RelationTuples;

// an object its module removed for good; ids are not used again, so a change of its relations that comes later is late
public class RemovedObject
{
    public string ObjectType { get; private set; }
    public string ObjectId { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private RemovedObject() { }
#pragma warning restore CS8618

    public RemovedObject(string objectType, Guid objectId)
    {
        ObjectType = objectType;
        ObjectId = objectId.ToString();
    }
}
