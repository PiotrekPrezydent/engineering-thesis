using Dara.BuildingBlocks.Integration.Authorization;
using System.Reflection;

namespace Dara.Api.Common.Authorization;

// a hub method checked by AuthorizationHubFilter before it runs:
// [RequirePermission(typeof(GroupPermission), nameof(GroupPermission.SendMessage), ObjectIdArgument = "groupId")]
// the permission is a static field of a permission type of <Module>AccessControl.cs, the argument holds the id of the
// entity; a method may carry several marks, each is checked
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute : Attribute
{
    public RequirePermissionAttribute(Type permissionsType, string permissionName)
    {
        Permission = permissionsType.GetField(permissionName, BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as IAccessPermission
            ?? throw new InvalidOperationException($"{permissionsType.Name}.{permissionName} is no static permission of a resource");
    }

    public IAccessPermission Permission { get; }

    public string ObjectIdArgument { get; init; } = "";
}
