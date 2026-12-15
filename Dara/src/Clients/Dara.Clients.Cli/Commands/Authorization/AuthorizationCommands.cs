using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Cli.Shell;
using Dara.Contracts.Authorization.Requests;

namespace Dara.Clients.Cli.Commands.Authorization;

// the schema of access, the relations of this client and of a resource, granting, revoking and checking; a subject
// type written as type#relation (e.g. group#member) means everybody in that relation with the subject
public sealed class AuthorizationCommands(ActingContext acting, AuthorizationPrinter printer, ConsoleOutput output) : ICommandSet
{
    private const string Tuple = "<type> <id> <relation> <subjectType>[#relation] <subjectId>";

    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("access schema", "access schema", "the resource types with their relations and permissions", SchemaAsync),
        new("access mine", "access mine", "the relations whose subject is this client or its account", MineAsync),
        new("access list", "access list <type> <id>", "the relations of one resource", ListAsync),
        new("access grant", $"access grant {Tuple}", "puts the subject in the relation to the resource", GrantAsync),
        new("access revoke", $"access revoke {Tuple}", "takes the subject out of the relation to the resource", RevokeAsync),
        new("access check", "access check <type> <permission> <id>", "whether this client has the permission on the resource",
            CheckAsync)
    ];

    private async Task SchemaAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintSchema((await acting.Api.Authorization.GetSchemaAsync(cancellationToken)).Items);
    }

    // the schema comes along to mark the relations the api grants
    private async Task MineAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        var api = acting.Api.Authorization;
        var schema = api.GetSchemaAsync(cancellationToken);
        var relations = await api.GetMyRelationsAsync(cancellationToken);
        printer.PrintRelations(relations.Items, (await schema).Items);
    }

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var type = arguments.RequiredText("type");
        var id = arguments.RequiredGuid("id");
        arguments.End();
        var api = acting.Api.Authorization;
        var schema = api.GetSchemaAsync(cancellationToken);
        var relations = await api.GetRelationsAsync(type, id, cancellationToken);
        printer.PrintRelations(relations.Items, (await schema).Items);
    }

    private async Task GrantAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var tuple = ReadTuple(arguments);
        await acting.Api.Authorization.GrantAsync(tuple, cancellationToken);
        output.Line($"granted {Describe(tuple)}");
    }

    private async Task RevokeAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var t = ReadTuple(arguments);
        await acting.Api.Authorization.RevokeAsync(t.ResourceType, t.ResourceId, t.Relation, t.SubjectType, t.SubjectId,
            t.SubjectRelation, cancellationToken);
        output.Line($"revoked {Describe(t)}");
    }

    private async Task CheckAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var type = arguments.RequiredText("type");
        var permission = arguments.RequiredText("permission");
        var id = arguments.RequiredGuid("id");
        arguments.End();
        var allowed = await acting.Api.Authorization.CheckAsync(type, permission, id, cancellationToken);
        printer.PrintCheck(type, permission, id, allowed);
    }

    private static GrantRelationRequest ReadTuple(CommandArguments arguments)
    {
        var type = arguments.RequiredText("type");
        var id = arguments.RequiredGuid("id");
        var relation = arguments.RequiredText("relation");
        var subjectType = arguments.RequiredText("subjectType");
        var subjectId = arguments.RequiredGuid("subjectId");
        arguments.End();

        string? subjectRelation = null;
        var hash = subjectType.IndexOf('#');
        if (hash >= 0)
        {
            subjectRelation = subjectType[(hash + 1)..];
            subjectType = subjectType[..hash];
            if (subjectType.Length == 0 || subjectRelation.Length == 0)
                throw new CommandUsageException("<subjectType>#relation needs both parts, e.g. group#member");
        }

        return new GrantRelationRequest(type, id, relation, subjectType, subjectId, subjectRelation);
    }

    private static string Describe(GrantRelationRequest t)
    {
        var subject = t.SubjectRelation is null ? $"{t.SubjectType}:{t.SubjectId}" : $"{t.SubjectType}:{t.SubjectId}#{t.SubjectRelation}";
        return $"{t.ResourceType}:{t.ResourceId}#{t.Relation}@{subject}";
    }
}
