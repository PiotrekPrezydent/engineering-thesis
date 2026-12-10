using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Exceptions;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Application.Access.Schema;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Authorization.Application.RelationTuples.Commands.ApplyRelationFacts;

// a repeated command changes nothing
public class ApplyRelationFactsCommandHandler : ICommandHandler<ApplyRelationFactsCommand>
{
    private readonly IRelationTupleRepository _tuples;
    private readonly IAppliedFactSequences _sequences;
    private readonly AccessSchemaStore _schema;
    private readonly ILogger<ApplyRelationFactsCommandHandler> _logger;

    public ApplyRelationFactsCommandHandler(IRelationTupleRepository tuples, IAppliedFactSequences sequences, AccessSchemaStore schema,
        ILogger<ApplyRelationFactsCommandHandler> logger)
    {
        _tuples = tuples;
        _sequences = sequences;
        _schema = schema;
        _logger = logger;
    }

    public async Task HandleAsync(ApplyRelationFactsCommand command)
    {
        foreach (var fact in command.Facts)
            EnsureFitsSchema(command.Module, fact);

        foreach (var fact in command.Facts)
        {
            if (await _sequences.TryAdvanceAsync(command.Module, command.SourceSequence, fact))
                await ApplyAsync(fact);
            else
                _logger.LogDebug("SKIPPED AN OLD FACT OF {Module}, SEQUENCE {SourceSequence}: {Fact}", command.Module, command.SourceSequence, fact);
        }
    }

    // the module and the schema in the database are of different versions; no retry changes that, so the queue parks the
    // command and the other facts go on
    private void EnsureFitsSchema(string module, RelationFactData fact)
    {
        if (fact.Kind == RelationFactKind.RemoveObject)
        {
            if (!_schema.HasResource(fact.Resource))
                throw new PermanentFailureException($"{module} removed an object of resource {fact.Resource} no module declares");
            return;
        }

        if (fact.Relation is null || fact.SubjectResource is null || fact.SubjectId is null)
            throw new PermanentFailureException($"{module} sent a fact without a relation or a subject: {fact}");

        var isDeclared = _schema.IsRelationDeclared(fact.Resource, fact.Relation, fact.SubjectResource);
        var rule = new RelationMustBeDeclaredRule(isDeclared, fact.Resource, fact.Relation, fact.SubjectResource);
        if (rule.IsBroken())
            throw new PermanentFailureException($"{module} sent a fact that does not fit the schema: {rule.Message}");
    }

    private async Task ApplyAsync(RelationFactData fact)
    {
        var objectId = fact.ResourceId.ToString();
        if (fact.Kind == RelationFactKind.RemoveObject)
        {
            await _tuples.RemoveByObjectAsync(fact.Resource, objectId);
            return;
        }

        var subjectId = fact.SubjectId!.Value.ToString();
        var existing = await _tuples.FindAsync(fact.Resource, objectId, fact.Relation!, fact.SubjectResource!, subjectId);
        switch (fact.Kind)
        {
            case RelationFactKind.Add when existing is null:
                await _tuples.AddAsync(RelationTuple.Create(fact.Resource, objectId, fact.Relation!, fact.SubjectResource!, subjectId));
                break;
            case RelationFactKind.Remove when existing is not null:
                _tuples.Remove(existing);
                break;
        }
    }
}
