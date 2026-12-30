namespace Dara.Modules.Groups.Domain.GroupMessages.Authors;

// the model that answered, whose key it used is in the run
public sealed record AgentAuthor(string ProviderName, string ModelName) : MessageAuthor;
