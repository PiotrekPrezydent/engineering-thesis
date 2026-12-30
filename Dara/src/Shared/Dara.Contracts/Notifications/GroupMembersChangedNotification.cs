namespace Dara.Contracts.Notifications;

// Change is one of GroupMemberChanges
public record GroupMembersChangedNotification(Guid GroupId, Guid MemberId, string Change);
