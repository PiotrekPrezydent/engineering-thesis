namespace Dara.BuildingBlocks.Application.DataAccess;

//commits changes to module

public interface IUnitOfWork
{
    public Task CommitAsync();
}
