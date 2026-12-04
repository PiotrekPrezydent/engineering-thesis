using Dara.BuildingBlocks.Application.Authorization;
using Dara.Modules.Authorization.Application.Schema;
using Dara.Modules.Authorization.Domain.Schema;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.Schema;

// the only writer of the stored schema (ADR-0035): Dara.MigrationService on every run, the in-memory test hosts at
// their start; compiles the declarations of all modules, stores the schema and its paths when the hash changed and
// removes the tuples of relations and the additional roles the new schema no longer declares
public static class AuthorizationSchemaWriter
{
    public static async Task<SchemaWriteResult> WriteAsync(AuthorizationContext context, IEnumerable<IModuleAuthorizationDefinition> definitions,
        DateTime now, CancellationToken cancellationToken = default)
    {
        var compiled = SchemaCompiler.Compile(AuthorizationSchemaDefinitions.ToModel(definitions));
        var repository = new AuthorizationSchemaRepository(context);

        var stored = await repository.FindAsync(cancellationToken);
        if (stored is null)
        {
            await repository.AddAsync(AuthorizationSchema.Create(compiled, now), cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return new SchemaWriteResult(SchemaWriteOutcome.Created, compiled.Hash, compiled.Paths.Values.Sum(p => p.Count), 0, 0);
        }

        var change = stored.Replace(compiled, now);
        if (change is null)
            return new SchemaWriteResult(SchemaWriteOutcome.Unchanged, compiled.Hash, compiled.Paths.Values.Sum(p => p.Count), 0, 0);

        var relations = change.RemovedRelations.ToArray();
        var tuples = await context.RelationTuples.Where(t => relations.Contains(t.ObjectType + "#" + t.Relation)).ToListAsync(cancellationToken);
        context.RelationTuples.RemoveRange(tuples);

        var roles = change.RemovedRoles.ToArray();
        var assignments = await context.RoleAssignments.Where(a => roles.Contains(a.RoleCode)).ToListAsync(cancellationToken);
        context.RoleAssignments.RemoveRange(assignments);

        await context.SaveChangesAsync(cancellationToken);
        return new SchemaWriteResult(SchemaWriteOutcome.Updated, compiled.Hash, compiled.Paths.Values.Sum(p => p.Count), tuples.Count, assignments.Count);
    }

    // the hash of the schema the code declares, without compiling it: the api compares it with the stored one
    public static string HashOf(IEnumerable<IModuleAuthorizationDefinition> definitions)
    {
        return AuthorizationSchemaDefinitions.ToModel(definitions).ComputeHash();
    }
}

public enum SchemaWriteOutcome
{
    Created,
    Unchanged,
    Updated
}

public sealed record SchemaWriteResult(SchemaWriteOutcome Outcome, string Hash, int Paths, int RemovedTuples, int RemovedAssignments)
{
    public override string ToString() =>
        $"{Outcome.ToString().ToLowerInvariant()} (hash {Hash[..12]}, {Paths} access paths, {RemovedTuples} tuples and {RemovedAssignments} additional roles removed)";
}
