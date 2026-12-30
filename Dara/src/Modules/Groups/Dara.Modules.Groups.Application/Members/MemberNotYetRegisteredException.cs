namespace Dara.Modules.Groups.Application.Members;

// the client of the request exists in identity, but groups has not processed it yet; the api answers 409 member_not_ready
// and the client tries again after a while
public class MemberNotYetRegisteredException : Exception
{
    public MemberNotYetRegisteredException(Guid memberId) : base($"Member {memberId} is not registered yet")
    {
        MemberId = memberId;
    }

    public Guid MemberId { get; }
}
