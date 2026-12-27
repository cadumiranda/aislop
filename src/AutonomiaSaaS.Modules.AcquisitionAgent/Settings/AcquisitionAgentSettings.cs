namespace AutonomiaSaaS.Modules.AcquisitionAgent.Settings;

/// <summary>
/// Configuração por tenant: um projeto Vercel por cliente e o teto de custo
/// de IA por tarefa, ambos definidos pelo admin.
/// </summary>
public sealed class AcquisitionAgentSettings
{
    public string VercelProjectId { get; set; } = "autonomia-saas";

    /// <summary>
    /// Teto de custo em USD por tarefa. O admin altera este valor no painel.
    /// </summary>
    public decimal MaxAiCostUsdPerTask { get; set; } = 1.00m;

    /// <summary>
    /// Último deployment de produção saudável deste tenant. Usado no rollback.
    /// </summary>
    public string? LastProductionDeploymentId { get; set; }
}

public interface IAcquisitionAgentTenantSettings
{
    Task<AcquisitionAgentSettings> GetAsync(CancellationToken cancellationToken = default);

    Task SetLastProductionDeploymentIdAsync(string? deploymentId, CancellationToken cancellationToken = default);
}
