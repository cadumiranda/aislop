using AutonomiaSaaS.Modules.AcquisitionAgent.Settings;

namespace AutonomiaSaaS.Modules.AcquisitionAgent.Tests;

internal sealed class FakeTenantSettings : IAcquisitionAgentTenantSettings
{
    public AcquisitionAgentSettings Settings { get; } = new()
    {
        VercelProjectId = "tenant-project",
        MaxAiCostUsdPerTask = 1.00m,
        LastProductionDeploymentId = "prod_prev_1",
    };

    public Task<AcquisitionAgentSettings> GetAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(Settings);

    public Task SetLastProductionDeploymentIdAsync(string? deploymentId, CancellationToken cancellationToken = default)
    {
        Settings.LastProductionDeploymentId = deploymentId;
        return Task.CompletedTask;
    }
}
