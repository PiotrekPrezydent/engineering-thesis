using System.Reflection;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Integration;

namespace Dara.Api.IntegrationTests;

// a message that waits in the outbox, the inbox or the queue of internal commands is found by the name of its class, so
// after another name the waiting ones are parked. A changed name here means: let the queues run empty before the update
public class StoredMessageNamesTests
{
    [Theory]
    [InlineData("Authorization", """
        RelationGrantedNotification RelationRevokedNotification RelationTuplesChangedIntegrationEvent
        """)]
    [InlineData("Groups", """
        AbortAgentRunCommand AbortRunWithoutMembersCommand AgentConfigurationRemovedNotification AgentRunCancelledNotification
        AgentRunCompletedNotification AgentRunFailedNotification AgentRunRejectedNotification AgentRunStartedNotification
        CancelToolCallCommand ClearGroupAgentCommand ClientRegisteredIntegrationEvent ClientRenamedIntegrationEvent
        ClientRevokedIntegrationEvent CreateMemberCommand EndPlanStepCommand ExecutionPlanApprovedNotification
        ExecutionPlanCreatedNotification GenerateExecutionPlanCommand GroupAgentChangedNotification GroupCreatedNotification
        GroupDeletedNotification GroupMessageSentNotification GroupOwnerChangedNotification GroupRenamedNotification HandOverGroupCommand
        InstalledPluginFunctionsChangedIntegrationEvent MarkMemberRevokedCommand MemberJoinedGroupNotification
        MemberLeftGroupNotification MemberRemovedFromGroupNotification MemberRevokedNotification
        MemberToolCallEndedNotification MemberToolCallRequestedNotification PlanGenerationFailedNotification
        PlanGenerationRequestedNotification PlanStepChangedNotification PlanStepReadyNotification RecordGroupMessageCommand
        RenameMemberCommand ReplaceMemberToolsCommand RequestMemberToolCallCommand TimeOutPlanGenerationCommand
        TimeOutToolCallCommand
        """)]
    [InlineData("Identity", """
        ClientRegisteredNotification ClientRenamedNotification ClientRevokedNotification RemoveExpiredClientCodesCommand
        """)]
    [InlineData("Plugins", """
        AddSubscriberCommand ClientRegisteredIntegrationEvent ClientRevokedIntegrationEvent DeletePluginFilesCommand
        DeleteUnusedReleaseFileCommand EndStorageServerScanCommand ImportServerFileCommand PluginCreatedNotification
        PluginDocumentationChangedNotification PluginInstallationChangedNotification PluginInstallationCreatedNotification
        PluginInstallationRemovedNotification PluginReleasePublishedNotification PluginRemovedNotification
        PluginSubscriberRevokedNotification RemoveInstallationCommand RevokeSubscriberCommand ScanStorageServerCommand
        StorageServerRegisteredNotification StorageServerRemovedNotification StorageServerScanEndedNotification
        UpdateInstallationDocumentationCommand UpdateInstallationTargetCommand
        """)]
    public void WaitingMessagesKeepTheirNames(string module, string names)
    {
        var types = Assembly.Load($"Dara.Modules.{module}.Application").GetTypes().Where(t => t is { IsClass: true, IsAbstract: false }).ToList();
        var commands = types.Where(t => !t.IsPublic && t.IsAssignableTo(typeof(ICommand)));
        var notifications = types.Where(t => t.IsAssignableTo(typeof(IDomainEventNotification)));
        var events = types.SelectMany(t => t.GetInterfaces())
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>))
            .Select(i => i.GenericTypeArguments[0]);

        Assert.Equal(names.Split([' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries),
            commands.Concat(notifications).Concat(events).Select(t => t.Name).Distinct().Order(StringComparer.Ordinal));
    }
}
