using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.Schema;

// the authorization schema of the whole server as the modules declare it in code (ADR-0035): entity types, flat
// permissions, roles and relations of the one graph of the server (a relation of a module may have a subject of a type
// of another module); built from the declarations of all modules, compiled into access paths by SchemaCompiler and stored by Dara.MigrationService;
// every list is sorted by its codes, so the same declarations give the same json and the same hash
public sealed record SchemaModel(
    IReadOnlyList<SchemaEntityType> EntityTypes,
    IReadOnlyList<SchemaPermission> Permissions,
    IReadOnlyList<SchemaRole> Roles,
    IReadOnlyList<SchemaRelation> Relations) : IValueObject
{
    // the version of the format of the stored schema; a change of the format (not of the declarations) raises it;
    // 2: one graph without projections, relations that are managed through the api
    public const int FormatVersion = 2;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    public static SchemaModel Create(IEnumerable<SchemaEntityType> entityTypes, IEnumerable<SchemaPermission> permissions,
        IEnumerable<SchemaRole> roles, IEnumerable<SchemaRelation> relations)
    {
        return new SchemaModel(
            entityTypes.OrderBy(t => t.Code, StringComparer.Ordinal).ToList(),
            permissions.OrderBy(p => p.Code, StringComparer.Ordinal).ToList(),
            roles.Select(r => r.Normalized()).OrderBy(r => r.Code, StringComparer.Ordinal).ToList(),
            relations.Select(r => r.Normalized()).OrderBy(r => r.ObjectType, StringComparer.Ordinal).ThenBy(r => r.Name, StringComparer.Ordinal).ToList());
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static SchemaModel FromJson(string json) =>
        JsonSerializer.Deserialize<SchemaModel>(json, JsonOptions) ?? throw new InvalidOperationException("the stored authorization schema is empty");

    // sha-256 of the json and the format version, lower case hex: the api compares it with the schema of its code
    public string ComputeHash()
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{FormatVersion}:{ToJson()}"));
        return Convert.ToHexStringLower(bytes);
    }
}

// a kind of entity, a node type of the graph, e.g. "Groups.Group"; IsCaller: the one type whose entities call the
// server (Identity.Client)
public sealed record SchemaEntityType(string Code, string Module, bool IsCaller = false);

// what a caller may do on one entity of the type, e.g. "groups.group.send_message"
public sealed record SchemaPermission(string Code, string EntityType);

// PermissionCodes: its own permissions; SubordinateCodes: roles of the same type a holder holds too;
// ManageableRoleCodes: the roles of the type a holder grants and revokes as additional roles; HeldBySelf: an entity
// of the caller type holds it on itself
public sealed record SchemaRole(
    string Code,
    string EntityType,
    string Module,
    IReadOnlyList<string> PermissionCodes,
    IReadOnlyList<string> SubordinateCodes,
    IReadOnlyList<string> ManageableRoleCodes,
    bool HeldBySelf = false)
{
    internal SchemaRole Normalized() => this with
    {
        PermissionCodes = Sorted(PermissionCodes),
        SubordinateCodes = Sorted(SubordinateCodes),
        ManageableRoleCodes = Sorted(ManageableRoleCodes)
    };

    internal static IReadOnlyList<string> Sorted(IEnumerable<string> codes) => codes.Distinct().Order(StringComparer.Ordinal).ToList();
}

// object#name@subject: the object type is of the declaring module, the subject type of any module; GrantCodes: roles
// on the object for the subject itself (the subject is a caller); Passes: a role on the subject gives a role on the
// object; Manageable: a caller that manages access to the object and every role the relation gives there establishes
// and removes its tuples through the api (Admin, Authorized, Viewer of a resource)
public sealed record SchemaRelation(
    string Name,
    string ObjectType,
    string SubjectType,
    IReadOnlyList<string> GrantCodes,
    IReadOnlyList<SchemaRolePass> Passes,
    bool Manageable = false)
{
    // every role of the object type the relation gives: those it grants and those it passes to
    [JsonIgnore]
    public IReadOnlyList<string> ObjectRoleCodes => GrantCodes.Concat(Passes.Select(p => p.ObjectRole)).Distinct().Order(StringComparer.Ordinal).ToList();

    [JsonIgnore]
    public string Key => $"{ObjectType}#{Name}";

    [JsonIgnore]
    public bool IsRecursive => ObjectType == SubjectType;

    internal SchemaRelation Normalized() => this with
    {
        GrantCodes = SchemaRole.Sorted(GrantCodes),
        Passes = Passes.Distinct().OrderBy(p => p.SubjectRole, StringComparer.Ordinal).ThenBy(p => p.ObjectRole, StringComparer.Ordinal).ToList()
    };
}

public sealed record SchemaRolePass(string SubjectRole, string ObjectRole);
