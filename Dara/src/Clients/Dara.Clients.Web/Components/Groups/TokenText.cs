using System.Globalization;

namespace Dara.Clients.Web.Components.Groups;

// the tokens of a run or of a row of usage; a model always reads something, so two zeros mean that the provider gave no
// numbers (the server saves a missing usage as zeros)
public static class TokenText
{
    public const string NotReported = "not reported";

    public static string Of(long input, long output) =>
        IsReported(input, output) ? $"{Number(input)} in, {Number(output)} out" : NotReported;

    public static bool IsReported(long input, long output) => input > 0 || output > 0;

    public static string Number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
