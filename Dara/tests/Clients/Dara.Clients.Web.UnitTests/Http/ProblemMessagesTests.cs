using System.Reflection;
using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Errors;

namespace Dara.Clients.Web.UnitTests.Http;

// every refusal of the server the panel can get has its own sentence
public class ProblemMessagesTests
{
    // only a device runs tool calls and refreshes a session
    private static readonly string[] OfDevices =
    [
        GroupsErrorCodes.ToolCallNotAwaiting, GroupsErrorCodes.InvalidToolCallResult,
        IdentityErrorCodes.RefreshExpired, IdentityErrorCodes.RefreshInvalid, IdentityErrorCodes.RefreshReused, IdentityErrorCodes.RefreshRevoked
    ];

    public static TheoryData<string> Codes => new(typeof(CommonErrorCodes).Assembly.GetTypes()
        .Where(type => type.Namespace == typeof(CommonErrorCodes).Namespace && type.Name.EndsWith("ErrorCodes", StringComparison.Ordinal))
        .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static))
        .Select(name => (string)name.GetRawConstantValue()!)
        .Except(OfDevices));

    [Theory]
    [MemberData(nameof(Codes))]
    public void EveryCodeHasASentence(string code)
    {
        // a status without a text of its own
        const int status = 418;
        var problem = new ApiProblem(code, "the detail of the server", status, []);

        Assert.NotEqual(ProblemMessages.ForStatus(status), problem.Message);
    }
}
