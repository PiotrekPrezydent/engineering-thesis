using System.Text.RegularExpressions;

namespace Dara.BuildingBlocks.Application.Authorization;

public static partial class ModuleAuthorizationDefinitionValidator
{
    // what one module can be checked for alone (the schema of all modules checks the rest when it is compiled), in the
    // formats of AccessCodes: the module name is lower case snake case; a type is "{module}.{resource}"; a permission
    // "{type}:{action}" of a declared type and only "{type}:manage_access" manages access; a role "{type}#{relation}"
    // of a declared type; codes are unique; a role allows only declared permissions of its own type, its
    // subordinates and manageable roles are declared roles of its type, without cycles, and a role that manages roles
    // has the permission that manages access; only a role of the caller type is held by itself; every permission is in
    // a role; a relation is on a declared type of the module, has a name in snake case unique on its object type, a
    // subject of a declared type of the module or a type code of another module, gives a role, grants roles of the
    // object type and passes roles of the subject type (declared ones, or role codes of the subject type of another
    // module) to roles of the object type, and a relation of a type to itself passes a role only to itself; the types
    // and roles of other modules, and whether a granting relation has a caller as its subject, are checked when the
    // schema of all modules is compiled
    public static void Validate(string moduleName, IModuleAuthorizationDefinition definition)
    {
        var errors = new List<string>();
        if (!string.Equals(definition.ModuleName, moduleName, StringComparison.OrdinalIgnoreCase))
            errors.Add($"the definition names module {definition.ModuleName}");

        if (!Name().IsMatch(definition.ModuleName))
            errors.Add($"module name {definition.ModuleName} is not in lower case snake case");

        var types = definition.GetEntityTypes().ToList();
        var permissions = definition.GetPermissions().ToList();
        var roles = definition.GetRoles().ToList();
        var relations = definition.GetRelations().ToList();

        var prefix = definition.ModuleName + ".";
        foreach (var type in types.Where(t => !TypeCode().IsMatch(t.Code) || !t.Code.StartsWith(prefix, StringComparison.Ordinal)))
            errors.Add($"type {type.Code} is not {prefix}<resource>");

        AddDuplicates(errors, "entity type", types.Select(t => t.Code));
        AddDuplicates(errors, "permission", permissions.Select(p => p.Code));
        AddDuplicates(errors, "role", roles.Select(r => r.Code));
        AddDuplicates(errors, "relation", relations.Select(r => $"{r.ObjectType.Code}#{r.Name}"));

        var typeCodes = types.Select(t => t.Code).ToHashSet(StringComparer.Ordinal);
        foreach (var permission in permissions)
        {
            if (!IsCodeOf(permission.Code, permission.EntityType.Code, ':'))
                errors.Add($"permission {permission.Code} is not {permission.EntityType.Code}:<action>");

            if (!typeCodes.Contains(permission.EntityType.Code))
                errors.Add($"permission {permission.Code} is on type {permission.EntityType.Code} the module does not declare");
        }

        var declared = permissions.ToHashSet();
        var rolesByCode = roles.GroupBy(r => r.Code, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        foreach (var role in roles)
            ValidateRole(errors, role, typeCodes, declared, rolesByCode);

        var allowed = roles.SelectMany(r => r.AllPermissions()).Select(p => p.Code).ToHashSet(StringComparer.Ordinal);
        var uncovered = permissions.Select(p => p.Code).Where(c => !allowed.Contains(c)).ToList();
        if (uncovered.Count > 0)
            errors.Add($"permissions that no role allows: {string.Join(", ", uncovered)}");

        foreach (var relation in relations)
            ValidateRelation(errors, relation, prefix, typeCodes, rolesByCode);

        if (errors.Count > 0)
            throw new InvalidOperationException($"module {moduleName} has an invalid authorization definition: {string.Join("; ", errors)}");
    }

    private static void ValidateRole(List<string> errors, RoleDefinition role, HashSet<string> typeCodes,
        HashSet<PermissionDefinition> declared, Dictionary<string, RoleDefinition> rolesByCode)
    {
        if (!IsCodeOf(role.Code, role.EntityType.Code, '#'))
            errors.Add($"role {role.Code} is not {role.EntityType.Code}#<relation>");

        if (!typeCodes.Contains(role.EntityType.Code))
            errors.Add($"role {role.Code} is on type {role.EntityType.Code} the module does not declare");

        var outside = role.Permissions.Where(p => p.EntityType.Code != role.EntityType.Code).Select(p => p.Code).ToList();
        if (outside.Count > 0)
            errors.Add($"role {role.Code} of type {role.EntityType.Code} allows permissions of another type: {string.Join(", ", outside)}");

        var undeclared = role.Permissions.Where(p => !declared.Contains(p)).Select(p => p.Code).ToList();
        if (undeclared.Count > 0)
            errors.Add($"role {role.Code} allows permissions the module does not declare: {string.Join(", ", undeclared)}");

        foreach (var subordinate in role.Subordinates)
        {
            if (!rolesByCode.TryGetValue(subordinate.Code, out var related))
                errors.Add($"role {role.Code} has subordinate {subordinate.Code} the module does not declare");
            else if (related.EntityType.Code != role.EntityType.Code)
                errors.Add($"role {role.Code} of type {role.EntityType.Code} has subordinate {subordinate.Code} of type {related.EntityType.Code}");
        }

        foreach (var code in role.ManageableRoleCodes)
        {
            if (!rolesByCode.TryGetValue(code, out var related))
                errors.Add($"role {role.Code} manages role {code} the module does not declare");
            else if (related.EntityType.Code != role.EntityType.Code)
                errors.Add($"role {role.Code} of type {role.EntityType.Code} manages role {code} of type {related.EntityType.Code}");
        }

        if (ReachesItself(role))
            errors.Add($"role {role.Code} is its own subordinate");

        if (role.HeldBySelf && !role.EntityType.IsCaller)
            errors.Add($"role {role.Code} is held by itself, which only a role of the caller type is");

        if (role.ManageableRoleCodes.Count > 0 && !role.AllPermissions().Any(p => p.ManagesAccess && p.EntityType.Code == role.EntityType.Code))
            errors.Add($"role {role.Code} manages roles without {role.EntityType.ManageAccessPermissionCode}");
    }

    private static void ValidateRelation(List<string> errors, RelationDefinition relation, string prefix, HashSet<string> typeCodes,
        Dictionary<string, RoleDefinition> rolesByCode)
    {
        var name = $"relation {relation.ObjectType.Code}#{relation.Name}";
        if (!Name().IsMatch(relation.Name))
            errors.Add($"{name} is not named in snake case");

        if (!typeCodes.Contains(relation.ObjectType.Code))
            errors.Add($"{name} is on type {relation.ObjectType.Code} the module does not declare");

        var subjectType = relation.SubjectTypeCode;
        var foreign = !subjectType.StartsWith(prefix, StringComparison.Ordinal);
        if (!foreign && !typeCodes.Contains(subjectType))
            errors.Add($"{name} has subject type {subjectType} the module does not declare");
        else if (foreign && !TypeCode().IsMatch(subjectType))
            errors.Add($"{name} has subject type {subjectType}, which is no type code <module>.<resource> of another module");

        if (relation.Grants.Count == 0 && relation.Passes.Count == 0)
            errors.Add($"{name} gives no role");

        foreach (var role in relation.Grants.Where(r => !IsRoleOf(r, relation.ObjectType, rolesByCode)))
            errors.Add($"{name} grants {role.Code}, no declared role of {relation.ObjectType.Code}");

        foreach (var pass in relation.Passes)
        {
            if (!foreign && !(rolesByCode.TryGetValue(pass.OnSubjectCode, out var onSubject) && onSubject.EntityType.Code == subjectType))
                errors.Add($"{name} passes {pass.OnSubjectCode}, no declared role of its subject type {subjectType}");
            else if (foreign && !IsCodeOf(pass.OnSubjectCode, subjectType, '#'))
                errors.Add($"{name} passes {pass.OnSubjectCode}, no role code {subjectType}#<relation> of its subject type");
            if (!IsRoleOf(pass.OnObject, relation.ObjectType, rolesByCode))
                errors.Add($"{name} passes to {pass.OnObject.Code}, no declared role of {relation.ObjectType.Code}");
            if (relation.ObjectType.Code == subjectType && pass.OnSubjectCode != pass.OnObject.Code)
                errors.Add($"{name} joins a type to itself, so it passes a role only to itself, not {pass.OnSubjectCode} to {pass.OnObject.Code}");
        }
    }

    // "{type}{separator}{name in snake case}"
    private static bool IsCodeOf(string code, string typeCode, char separator)
    {
        var prefix = typeCode + separator;
        return code.StartsWith(prefix, StringComparison.Ordinal) && Name().IsMatch(code[prefix.Length..]);
    }

    private static bool IsRoleOf(RoleDefinition role, EntityTypeDefinition type, Dictionary<string, RoleDefinition> rolesByCode)
    {
        return rolesByCode.ContainsKey(role.Code) && role.EntityType.Code == type.Code;
    }

    private static bool ReachesItself(RoleDefinition role)
    {
        var pending = new Stack<RoleDefinition>(role.Subordinates);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (pending.Count > 0)
        {
            var next = pending.Pop();
            if (next.Code == role.Code)
                return true;

            if (!seen.Add(next.Code))
                continue;

            foreach (var subordinate in next.Subordinates)
                pending.Push(subordinate);
        }

        return false;
    }

    private static void AddDuplicates(List<string> errors, string kind, IEnumerable<string> codes)
    {
        foreach (var code in codes.GroupBy(c => c, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key))
            errors.Add($"{kind} {code} is declared more than once");
    }

    [GeneratedRegex("^[a-z][a-z0-9_]*$")]
    private static partial Regex Name();

    [GeneratedRegex("^[a-z][a-z0-9_]*\\.[a-z][a-z0-9_]*$")]
    private static partial Regex TypeCode();
}
