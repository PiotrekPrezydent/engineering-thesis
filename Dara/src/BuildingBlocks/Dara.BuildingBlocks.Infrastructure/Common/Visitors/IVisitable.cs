namespace Dara.BuildingBlocks.Infrastructure.Common.Visitors;

public interface IVisitable<out T> where T : class
{
    void Accept(IVisitor<T> visitor);
}
