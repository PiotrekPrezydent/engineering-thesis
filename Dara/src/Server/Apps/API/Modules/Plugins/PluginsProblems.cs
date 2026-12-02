using Dara.Server.Apps.API.Common.Errors;
using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Application.Releases;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries.Rules;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers.Rules;
using Dara.Server.Modules.Plugins.Domain.PluginCollections.Rules;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations.Rules;
using Dara.Server.Modules.Plugins.Domain.Plugins.Rules;
using Dara.Shared.Contracts.Errors;

namespace Dara.Server.Apps.API.Modules.Plugins;

// rules of plugins that are no validation: a repeated or clashing state (409), something the client or the plugin does
// not have (404); there is no 403, plugins have no owner check (ADR-0029 point 8.3)
public static class PluginsProblems
{
    public static IResult? From(IBuisnessRule rule)
    {
        return rule switch
        {
            PluginCannotBeAddedTwiceRule or CollectionCannotBeSubscribedTwiceRule or PluginNameMustBeUniqueInCollectionRule
                or ReleaseMustDifferFromEarlierRule or ReleaseMustDifferFromTargetRule or VariableKeyMustBeUniqueRule
                or VariableMustNotBeBoundRule or PluginMustNotBeRemovedRule => DomainProblems.Conflict(rule),
            PluginMustBeOnClientRule or FunctionMustBelongToInstallationRule or FunctionMustExistRule or ParameterMustExistRule
                or VariableMustExistRule or ReleaseMustBelongToPluginRule => DomainProblems.NotFound(rule.Message),
            _ => null
        };
    }

    // a file the server cannot map: 400 plugin_rejected with the list of problems of the file
    public static IResult Rejected(PluginAssemblyRejectedException exception)
    {
        var extensions = new Dictionary<string, object?>
        {
            ["code"] = ApiErrorCodes.PluginRejected,
            ["problems"] = exception.Problems
        };

        return TypedResults.Problem(detail: exception.Message, statusCode: StatusCodes.Status400BadRequest, extensions: extensions);
    }

    public static IResult BadRequest(string detail)
    {
        return DomainProblems.Problem(StatusCodes.Status400BadRequest, ApiErrorCodes.RuleBroken, detail);
    }
}
