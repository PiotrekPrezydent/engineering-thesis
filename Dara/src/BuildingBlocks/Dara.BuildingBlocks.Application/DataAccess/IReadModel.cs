namespace Dara.BuildingBlocks.Application.DataAccess;

public interface IReadModel
{
    public IQueryable<TEntity> Query<TEntity>() where TEntity : class;
}
