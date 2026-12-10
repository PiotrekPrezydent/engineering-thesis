using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.UnitTests.DataAccess;
using Dara.BuildingBlocks.UnitTests.Messages;

namespace Dara.BuildingBlocks.UnitTests.Handlers;

// stands for a command handler with its unit of work: the effect and ProcessedDate of the command in one SaveChanges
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

    public Task HandleAsync(EffectCommand command) => _probe.RunAsync(command.Name, null, () => SaveEffectAsync(command.Name));

    public Task HandleAsync(OrderedEffectCommand command) => _probe.RunAsync(command.Name, null, () => SaveEffectAsync(command.Name));

    public Task HandleAsync(GroupedEffectCommand command) => _probe.RunAsync(command.Name, command.Group, () => SaveEffectAsync(command.Name));

    private async Task SaveEffectAsync(string name)
    {
        _context.Effects.Add(new Effect { Name = name });
        await _context.SaveChangesAsync();
    }
}
