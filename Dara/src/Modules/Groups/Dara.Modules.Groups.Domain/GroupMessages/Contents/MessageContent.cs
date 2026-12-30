namespace Dara.Modules.Groups.Domain.GroupMessages.Contents;

// the whole group reads messages, so plans and results stay in the run and the tool call and a message has only their ids
public abstract record MessageContent : IValueObject;
