using System.Text.Json;
using Dara.Clients.Sdk.Session;
using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Errors;

namespace Dara.Clients.Desktop.Device;

// one sentence for the user per way a sign-in can fail; the words for the codes of the server are those of the panel
public static class SignInProblems
{
    public static string Of(SignInResult refusal, Uri server) => refusal.ErrorCode switch
    {
        // every refusal of Dara has a code
        null => NotDara(server),
        CommonErrorCodes.TooManyRequests => ProblemMessages.TooManyRequests(refusal.RetryAfter),
        var code => ProblemMessages.For(code, 400)
    };

    // null for an exception that is no answer to a wrong address or a broken network: that one is a bug and goes on
    public static string? Of(Exception failure, Uri server) => failure switch
    {
        HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError } =>
            $"There is no computer with the name {server.Host}. Check the address.",
        HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError } =>
            $"{ServerAddress.Show(server)} has no secure connection this computer trusts. Check the address and the certificate of the server.",
        // a status means that something answered, and the answer was not one of Dara
        HttpRequestException { HttpRequestError: HttpRequestError.InvalidResponse } or HttpRequestException { StatusCode: not null }
            or JsonException or NotSupportedException => NotDara(server),
        HttpRequestException => $"Nothing answers at {ServerAddress.Show(server)}. Check the address and that the server runs.",
        OperationCanceledException => $"{ServerAddress.Show(server)} did not answer in time. Check the address and the network.",
        IOException or UnauthorizedAccessException => $"The files of this device cannot be written: {failure.Message}",
        _ => null
    };

    private static string NotDara(Uri server) => $"{ServerAddress.Show(server)} answers, but not as a Dara server. Check the address.";
}
