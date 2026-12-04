using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.RelationTuples.Rules;

// only a tuple that exists can be revoked
public class RelationMustBeEstablishedRule : IBuisnessRule
{
    private readonly RelationTuple? _tuple;

    public RelationMustBeEstablishedRule(RelationTuple? tuple)
    {
        _tuple = tuple;
    }

    public string Message => "The subject is not in this relation to the entity";

    public bool IsBroken()
    {
        return _tuple is null;
    }
}
