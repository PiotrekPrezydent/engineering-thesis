namespace Dara.Shared.Contracts.Orchestration;

public static class StepResultLimits
{
    // 256 KB of json
    public const int MaxResultJsonLength = 262144;
    public const int MaxErrorLength = 2000;
}
