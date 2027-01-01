namespace Dara.Modules.Groups.Domain.AgentOwners.Rules;

public class ModelNameMustBeValidRule : IBusinessRule
{
    public const int MaxLength = 200;

    private readonly string? _modelName;

    public ModelNameMustBeValidRule(string? modelName)
    {
        _modelName = modelName;
    }

    public string Message => $"Model name must have 1 to {MaxLength} characters";

    public bool IsBroken()
    {
        return string.IsNullOrWhiteSpace(_modelName) || _modelName.Trim().Length > MaxLength;
    }
}
