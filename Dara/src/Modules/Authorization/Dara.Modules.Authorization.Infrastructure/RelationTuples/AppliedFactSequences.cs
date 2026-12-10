using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Application.RelationTuples.Commands.ApplyRelationFacts;
using Dara.Modules.Authorization.Infrastructure.Persistence;

namespace Dara.Modules.Authorization.Infrastructure.RelationTuples;

public class AppliedFactSequences : IAppliedFactSequences
{
    private readonly AuthorizationContext _context;

    public AppliedFactSequences(AuthorizationContext context)
    {
        _context = context;
    }

    public async Task<bool> TryAdvanceAsync(string module, long sourceSequence, RelationFactData fact)
    {
        var obj = $"{fact.Resource}:{fact.ResourceId}";
        var subject = $"{fact.SubjectResource}:{fact.SubjectId}";
        var isRemovedObject = fact.Kind == RelationFactKind.RemoveObject;
        var key = isRemovedObject ? obj : $"{obj}#{fact.Relation}@{subject}";

        // find sees the rows of the earlier facts of the same message, which are not saved yet
        var applied = await _context.AppliedFacts.FindAsync(module, key);
        if (applied?.SourceSequence > sourceSequence)
            return false;

        if (!isRemovedObject && (await IsRemovedLaterAsync(obj) || await IsRemovedLaterAsync(subject)))
            return false;

        if (applied is null)
            _context.AppliedFacts.Add(new AppliedFact { Module = module, Key = key, SourceSequence = sourceSequence });
        else
            applied.SourceSequence = sourceSequence;
        return true;

        async Task<bool> IsRemovedLaterAsync(string removed) =>
            (await _context.AppliedFacts.FindAsync(module, removed))?.SourceSequence > sourceSequence;
    }
}
