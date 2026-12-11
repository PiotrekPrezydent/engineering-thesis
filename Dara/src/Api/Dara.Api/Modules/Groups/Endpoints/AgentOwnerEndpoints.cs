using Dara.Api.Authorization;
using Dara.Api.Modules.Groups.Mapping;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddApiKey;
using Dara.Modules.Groups.Application.AgentOwners.Commands.ChangeAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Commands.ChangeApiKey;
using Dara.Modules.Groups.Application.AgentOwners.Commands.RemoveAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Commands.RemoveApiKey;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentOwners.Queries.GetAgentConfigurations;
using Dara.Modules.Groups.Application.AgentOwners.Queries.GetAgentUsage;
using Dara.Modules.Groups.Application.AgentOwners.Queries.GetApiKeys;
using Dara.Modules.Identity.Application.AccessControl;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Dara.Api.Modules.Groups.Endpoints;

// the api keys, agent configurations and token usage of an account; they have no resource of their own, so the
// permissions are those of the account (manage_user, get_user for the usage). A key or configuration that is not on
// the account is 404
public static class AgentOwnerEndpoints
{
    public static IEndpointRouteBuilder MapAgentOwnerEndpoints(this IEndpointRouteBuilder app)
    {
        var users = app.MapGroup(AgentOwnerRoutes.Prefix);

        users.MapGet(AgentOwnerRoutes.ApiKeysTemplate, GetApiKeysAsync)
            .RequirePermission(IdentityAuth.User, IdentityAuth.Permissions.ManageUser, "userId");
        users.MapPost(AgentOwnerRoutes.ApiKeysTemplate, AddApiKeyAsync)
            .RequirePermission(IdentityAuth.User, IdentityAuth.Permissions.ManageUser, "userId");
        users.MapPatch(AgentOwnerRoutes.ApiKeyTemplate, ChangeApiKeyAsync)
            .RequirePermission(IdentityAuth.User, IdentityAuth.Permissions.ManageUser, "userId");
        users.MapDelete(AgentOwnerRoutes.ApiKeyTemplate, RemoveApiKeyAsync)
            .RequirePermission(IdentityAuth.User, IdentityAuth.Permissions.ManageUser, "userId");
        users.MapGet(AgentOwnerRoutes.AgentConfigurationsTemplate, GetAgentConfigurationsAsync)
            .RequirePermission(IdentityAuth.User, IdentityAuth.Permissions.ManageUser, "userId");
        users.MapPost(AgentOwnerRoutes.AgentConfigurationsTemplate, AddAgentConfigurationAsync)
            .RequirePermission(IdentityAuth.User, IdentityAuth.Permissions.ManageUser, "userId");
        users.MapPut(AgentOwnerRoutes.AgentConfigurationTemplate, ChangeAgentConfigurationAsync)
            .RequirePermission(IdentityAuth.User, IdentityAuth.Permissions.ManageUser, "userId");
        users.MapDelete(AgentOwnerRoutes.AgentConfigurationTemplate, RemoveAgentConfigurationAsync)
            .RequirePermission(IdentityAuth.User, IdentityAuth.Permissions.ManageUser, "userId");
        users.MapGet(AgentOwnerRoutes.AgentUsageTemplate, GetAgentUsageAsync)
            .RequirePermission(IdentityAuth.User, IdentityAuth.Permissions.GetUser, "userId");

        return app;
    }

    // the name and provider, never the key
    private static async Task<Ok<ListResponse<ApiKeyResponse>>> GetApiKeysAsync(Guid userId, IGroupsModule groups)
    {
        var keys = await groups.ExecuteQueryAsync<GetApiKeysQuery, List<ApiKeyDto>>(new GetApiKeysQuery(userId));
        return TypedResults.Ok(new ListResponse<ApiKeyResponse>(keys.Select(k => k.ToResponse()).ToList()));
    }

    // one key has no route, so Location is the list
    private static async Task<Created<AddApiKeyResponse>> AddApiKeyAsync(Guid userId, AddApiKeyRequest request, IGroupsModule groups)
    {
        var apiKeyId = await groups.ExecuteCommandAsync<AddApiKeyCommand, Guid>(
            new AddApiKeyCommand(userId, request.Name, request.ProviderName, request.Key));

        return TypedResults.Created(AgentOwnerRoutes.ApiKeys(userId), new AddApiKeyResponse(apiKeyId));
    }

    // null leaves the field as it is; the provider of a key does not change
    private static async Task<NoContent> ChangeApiKeyAsync(Guid userId, Guid apiKeyId, ChangeApiKeyRequest request, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new ChangeApiKeyCommand(userId, apiKeyId, request.Name, request.Key));
        return TypedResults.NoContent();
    }

    // a key a configuration still uses 409 agent_api_key_in_use
    private static async Task<NoContent> RemoveApiKeyAsync(Guid userId, Guid apiKeyId, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new RemoveApiKeyCommand(userId, apiKeyId));
        return TypedResults.NoContent();
    }

    private static async Task<Ok<ListResponse<AgentConfigurationResponse>>> GetAgentConfigurationsAsync(Guid userId, IGroupsModule groups)
    {
        var configurations = await groups.ExecuteQueryAsync<GetAgentConfigurationsQuery, List<AgentConfigurationDto>>(
            new GetAgentConfigurationsQuery(userId));

        return TypedResults.Ok(new ListResponse<AgentConfigurationResponse>(configurations.Select(c => c.ToResponse()).ToList()));
    }

    // one configuration has no route, so Location is the list
    private static async Task<Created<AddAgentConfigurationResponse>> AddAgentConfigurationAsync(Guid userId,
        SaveAgentConfigurationRequest request, IGroupsModule groups)
    {
        var configurationId = await groups.ExecuteCommandAsync<AddAgentConfigurationCommand, Guid>(new AddAgentConfigurationCommand(
            userId, request.Name, request.ProviderName, request.ModelName, request.ApiKeyId, request.Endpoint, request.SystemPrompt));

        return TypedResults.Created(AgentOwnerRoutes.AgentConfigurations(userId), new AddAgentConfigurationResponse(configurationId));
    }

    // the whole configuration at once
    private static async Task<NoContent> ChangeAgentConfigurationAsync(Guid userId, Guid configurationId,
        SaveAgentConfigurationRequest request, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new ChangeAgentConfigurationCommand(userId, configurationId, request.Name, request.ProviderName,
            request.ModelName, request.ApiKeyId, request.Endpoint, request.SystemPrompt));
        return TypedResults.NoContent();
    }

    // the groups with this configuration lose their agent
    private static async Task<NoContent> RemoveAgentConfigurationAsync(Guid userId, Guid configurationId, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new RemoveAgentConfigurationCommand(userId, configurationId));
        return TypedResults.NoContent();
    }

    // input and output tokens per key, configuration and model
    private static async Task<Ok<ListResponse<AgentUsageResponse>>> GetAgentUsageAsync(Guid userId, IGroupsModule groups)
    {
        var usage = await groups.ExecuteQueryAsync<GetAgentUsageQuery, List<AgentUsageDto>>(new GetAgentUsageQuery(userId));
        return TypedResults.Ok(new ListResponse<AgentUsageResponse>(usage.Select(u => u.ToResponse()).ToList()));
    }
}
