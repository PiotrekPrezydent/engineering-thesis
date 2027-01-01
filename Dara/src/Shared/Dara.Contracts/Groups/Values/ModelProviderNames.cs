namespace Dara.Contracts.Groups.Values;

// the model providers of the server, as an api key and an agent configuration name them
public static class ModelProviderNames
{
    public const string Google = "google";
    // openai itself and every model server with the same api
    public const string OpenAi = "openai";

    public static IReadOnlyList<string> All { get; } = [Google, OpenAi];
}
