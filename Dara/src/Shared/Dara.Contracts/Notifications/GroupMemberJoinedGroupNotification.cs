using Dara.Contracts.StateSnapshots;

namespace Dara.Contracts.Notifications;

public record GroupMemberJoinedGroupNotification(Guid GroupId, GroupMemberSnapshot GroupMember);