namespace Dara.Modules.Authorization.Domain.RelationTuples.Rules;

public class RelationCannotBeEstablishedTwiceRule : IBusinessRule
{
    private readonly bool _isEstablished;

    public RelationCannotBeEstablishedTwiceRule(bool isEstablished)
    {
        _isEstablished = isEstablished;
    }

    public string Message => "The subject is in this relation to the entity already";

    public bool IsBroken()
    {
        return _isEstablished;
    }
}
