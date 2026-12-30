using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.UnitTests.DataAccess;
using Dara.BuildingBlocks.UnitTests.Messages;

namespace Dara.BuildingBlocks.UnitTests.Handlers;

// stands for a command handler with its unit of work: one SaveChanges for the effect and what else the scope tracks; the Probe
// fails or holds the handler between its change and the save
public class EffectCommandHandler :
    ICommandHandler<EffectCommand>,
    ICommandHandler<OrderedEffectCommand>,
    ICommandHandler<GroupedEffectCommand>
{
    private readonly TestDbContext _context;
    private readonly Probe _probe;

    public EffectCommandHandler(TestDbContext context, Probe probe)
    {
        _context = context;
        _probe = probe;
    }

    public Task HandleAsync(EffectCommand command) => AddEffectAsync(command.Name);

    public Task HandleAsync(OrderedEffectCommand command) => AddEffectAsync(command.Name);

    public Task HandleAsync(GroupedEffectCommand command) => AddEffectAsync(command.Name, command.Group);

    private Task AddEffectAsync(string name, string? group = null)
    {
        _context.Effects.Add(new Effect { Name = name });
        return _probe.RunAsync(name, group, () => _context.SaveChangesAsync());
    }
}
