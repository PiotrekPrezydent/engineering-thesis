using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;

namespace Dara.Clients.Cli.Commands.Authorization;

// the schema of access, the relations of this client and of a resource, the check of a permission
public sealed class AuthorizationCommands(DaraClient client, AuthorizationPrinter printer) : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("access schema", "access schema", "the resource types with their relations and permissions", SchemaAsync),
        new("access mine", "access mine", "the relations whose subject is this client or its account", MineAsync),
        new("access list", "access list <type> <id>", "the relations of one resource", ListAsync),
        new("access check", "access check <type> <permission> <id>", "whether this client has the permission on the resource",
            CheckAsync)
    ];

    private async Task SchemaAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintSchema((await client.Api.Authorization.GetSchemaAsync(cancellationToken)).Items);
    }

    // the schema comes along to mark the relations the api grants
    private async Task MineAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        var api = client.Api.Authorization;
        var schema = api.GetSchemaAsync(cancellationToken);
        var relations = await api.GetMyRelationsAsync(cancellationToken);
        printer.PrintRelations(relations.Items, (await schema).Items);
    }

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var type = arguments.RequiredText("type");
        var id = arguments.RequiredGuid("id");
        arguments.End();
        var api = client.Api.Authorization;
        var schema = api.GetSchemaAsync(cancellationToken);
        var relations = await api.GetRelationsAsync(type, id, cancellationToken);
        printer.PrintRelations(relations.Items, (await schema).Items);
    }

    private async Task CheckAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var type = arguments.RequiredText("type");
        var permission = arguments.RequiredText("permission");
        var id = arguments.RequiredGuid("id");
        arguments.End();
        var allowed = await client.Api.Authorization.CheckAsync(type, permission, id, cancellationToken);
        printer.PrintCheck(type, permission, id, allowed);
    }
}
