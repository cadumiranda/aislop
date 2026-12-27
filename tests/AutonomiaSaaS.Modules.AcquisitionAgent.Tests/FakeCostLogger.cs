using AutonomiaSaaS.Modules.AgentRuntime.CostLogger;

namespace AutonomiaSaaS.Modules.AcquisitionAgent.Tests;

internal sealed class FakeCostLogger : ICostLogger
{
    public decimal CostForTask { get; set; }
    public List<long> RequestedTaskIds { get; } = new();

    public Task LogAsync(ModelCallCost cost, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<decimal> GetTotalCostForTaskAsync(long taskId, CancellationToken cancellationToken = default)
    {
        RequestedTaskIds.Add(taskId);
        return Task.FromResult(CostForTask);
    }

    public Task<decimal> GetTotalCostSinceAsync(string agentName, DateTimeOffset since, CancellationToken cancellationToken = default)
        => Task.FromResult(0m);

    public Task<long> GetAccumulatedTokensForTaskAsync(long taskId, CancellationToken cancellationToken = default)
        => Task.FromResult(0L);
}
