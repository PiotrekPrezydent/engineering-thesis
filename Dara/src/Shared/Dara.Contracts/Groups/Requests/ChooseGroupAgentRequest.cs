namespace Dara.Contracts.Groups.Requests;

// a configuration of the group owner, null leaves the group without an agent
public record ChooseGroupAgentRequest(Guid? AgentConfigurationId);
