using Dara.Measurements.Plans;

namespace Dara.Measurements.UnitTests;

public class PlanningLogTests
{
    // the text of the line is checked on the side of the server by ExecutionPlanGeneratorTests
    [Fact]
    public async Task CountsComeFromTheLineOfTheRun()
    {
        var run = Guid.NewGuid();
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllLinesAsync(path,
            [
                "\e[95m[Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.ExecutionPlanGenerator]\e[0m \e[33m[Groups]\e[0m",
                $"\e[36m[.2740]\e[0m Planning of run {Guid.NewGuid()} took 1 response(s) of the model, 0 call(s) sent back",
                $"\e[36m[.3680]\e[0m Planning of run {run} took 12 response(s) of the model, 3 call(s) sent back"
            ], TestContext.Current.CancellationToken);

            Assert.Equal((12, 3), await new PlanningLog(path).ReadAsync(run, TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
