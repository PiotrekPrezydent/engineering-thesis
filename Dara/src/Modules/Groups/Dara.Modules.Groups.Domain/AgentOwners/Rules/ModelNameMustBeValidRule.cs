namespace Dara.Modules.Groups.Domain.AgentOwners.Rules;

// may be empty, a run then fails and says that the model name is missing
public class ModelNameMustBeValidRule : IBusinessRule
{
    public const int MaxLength = 200;

    private readonly string? _modelName;

    public ModelNameMustBeValidRule(string? modelName)
    {
        _modelName = modelName;
    }

    public string Message => $"Model name must be given and have at most {MaxLength} characters";

    public bool IsBroken()
    {
        return _modelName is null || _modelName.Trim().Length > MaxLength;
    }
}
