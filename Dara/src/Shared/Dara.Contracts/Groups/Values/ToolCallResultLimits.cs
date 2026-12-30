namespace Dara.Contracts.Groups.Values;

public static class ToolCallResultLimits
{
    // 256 KB of json, counted in bytes of utf-8
    public const int MaxResultJsonLength = 262144;
    public const int MaxErrorLength = 2000;
}
