namespace Dara.Contracts.Http;

public static class ApiHeaders
{
    // the id of the client the caller acts for, without it the caller acts for itself
    public const string ActAs = "X-Act-As";
}
