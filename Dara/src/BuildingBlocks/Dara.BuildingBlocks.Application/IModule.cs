using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Queries;

namespace Dara.BuildingBlocks.Application;

public interface IModule
{
    Task ExecuteCommandAsync<TCommand>(TCommand command) where TCommand : ICommand;
    
    Task<TResult> ExecuteCommandAsync<TCommand, TResult>(TCommand command) where TCommand : ICommand<TResult>;
    
    Task<TResult> ExecuteQueryAsync<TQuery,TResult>(TQuery query) where TQuery : IQuery<TResult>;
}