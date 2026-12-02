using Dara.Contracts.StateSnapshots;

namespace Dara.Contracts.Notifications;

public record GroupMemberLeftGroupNotification(Guid GroupId, GroupMemberSnapshot GroupMember);