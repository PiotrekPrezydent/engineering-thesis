using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.RelationTuples.Rules;

// public access (the subject "*") comes only from a module or the seed, never from the api
public class ManagedRelationNamesOneSubjectRule : IBuisnessRule
{
    private readonly string _subjectId;

    public ManagedRelationNamesOneSubjectRule(string subjectId)
    {
        _subjectId = subjectId;
    }

    public string Message => "A relation established through the api names one subject, not every entity (\"*\")";

    public bool IsBroken()
    {
        return _subjectId == Access.CallerAccess.AllEntities;
    }
}
