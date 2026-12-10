namespace Dara.BuildingBlocks.Domain.Rules;

public interface IBusinessRule
{
    public string Message { get; }
    public bool IsBroken();
}
