using System.Text.Json;
using AutonomiaSaaS.Modules.AcquisitionAgent.Domain;
using AutonomiaSaaS.Modules.AcquisitionAgent.Settings;
using AutonomiaSaaS.Modules.AgentRuntime;
using AutonomiaSaaS.Modules.AgentRuntime.CostLogger;
using AutonomiaSaaS.Modules.AgentRuntime.ModelRouting;
using AutonomiaSaaS.Modules.BusinessCore.Domain;
using AutonomiaSaaS.Modules.BusinessCore.Services;
using AutonomiaSaaS.Modules.RiskGate.Domain;
using AutonomiaSaaS.Modules.RiskGate.Services;

namespace AutonomiaSaaS.Modules.AcquisitionAgent.Services;

/// <summary>
/// Implementa a sequência de 8 passos da seção 5 da especificação técnica
/// como uma classe C# comum, deliberadamente SEM depender de
/// OrchardCore.Workflows. Cada passo é um método privado curto, chamado em
/// sequência fixa — nunca um loop de raciocínio livre — seguindo o mesmo
/// princípio de "workflow determinístico" que motivou o desenho da seção 5
/// do documento de arquitetura.
/// </summary>
public interface IAcquisitionAgentOrchestrator
{
    Task<GenerateLandingPageResult> GenerateLandingPageAsync(
        string tenantId, string businessDescription, CancellationToken cancellationToken = default);

    Task<PromoteToProductionResult> PromoteToProductionAsync(
        long productionTaskId, string stagingDeploymentId, CancellationToken cancellationToken = default);
}

public sealed class AcquisitionAgentOrchestrator : IAcquisitionAgentOrchestrator
{
    private const string AgentName = "acquisition_agent";

    private readonly IAgentRuntime _agentRuntime;
    private readonly ITaskRiskGateway _taskRiskGateway;
    private readonly IAgentTaskStore _agentTaskStore;
    private readonly IDeploymentClient _deploymentClient;
    private readonly ICostLogger _costLogger;
    private readonly IAcquisitionAgentTenantSettings _tenantSettings;

    public AcquisitionAgentOrchestrator(
        IAgentRuntime agentRuntime,
        ITaskRiskGateway taskRiskGateway,
        IAgentTaskStore agentTaskStore,
        IDeploymentClient deploymentClient,
        ICostLogger costLogger,
        IAcquisitionAgentTenantSettings tenantSettings)
    {
        _agentRuntime = agentRuntime;
        _taskRiskGateway = taskRiskGateway;
        _agentTaskStore = agentTaskStore;
        _deploymentClient = deploymentClient;
        _costLogger = costLogger;
        _tenantSettings = tenantSettings;
    }

    public async Task<GenerateLandingPageResult> GenerateLandingPageAsync(
        string tenantId, string businessDescription, CancellationToken cancellationToken = default)
    {
        var settings = await _tenantSettings.GetAsync(cancellationToken).ConfigureAwait(false);

        var landingPageProposal = await _taskRiskGateway.ProposeActionAsync(
            new ProposeActionRequest(
                AgentName: AgentName,
                ActionKey: ActionRiskCatalog.LowRiskActions.GerarVariacaoLandingPage,
                ActionDescription: "Gerar landing page",
                EstimatedCostTokens: 0,
                RollbackAction: "redeploy_commit_anterior"),
            cancellationToken).ConfigureAwait(false);

        LandingPagePlan plan;
        try
        {
            plan = await PlanLandingPageAsync(
                tenantId, landingPageProposal.TaskId, businessDescription, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception)
        {
            await RevertIfPossibleAsync(landingPageProposal.TaskId, cancellationToken).ConfigureAwait(false);
            return Failed(landingPageProposal.TaskId, "Não foi possível gerar a landing page.");
        }

        var costUsd = await _costLogger.GetTotalCostForTaskAsync(landingPageProposal.TaskId, cancellationToken)
            .ConfigureAwait(false);
        if (costUsd > settings.MaxAiCostUsdPerTask)
        {
            await RevertIfPossibleAsync(landingPageProposal.TaskId, cancellationToken).ConfigureAwait(false);
            return Failed(
                landingPageProposal.TaskId,
                $"O custo de IA desta tarefa (US$ {costUsd:0.0000}) ultrapassou o teto configurado pelo admin (US$ {settings.MaxAiCostUsdPerTask:0.00}).");
        }

        DeploymentResult stagingDeployment;
        try
        {
            var request = new DeploymentRequest
            {
                ProjectId = settings.VercelProjectId,
                DeploymentName = DeploymentNameSanitizer.Sanitize(plan.Headline),
                Files = new Dictionary<string, string> { ["index.html"] = plan.Html },
            };

            stagingDeployment = await _deploymentClient
                .DeployToStagingAsync(request, cancellationToken)
                .ConfigureAwait(false);

            var stagingHealth = await _deploymentClient
                .CheckDeploymentAsync(stagingDeployment.DeploymentId, cancellationToken)
                .ConfigureAwait(false);

            if (!stagingHealth.IsHealthy)
            {
                await RevertIfPossibleAsync(landingPageProposal.TaskId, cancellationToken).ConfigureAwait(false);
                return new GenerateLandingPageResult(
                    LandingPageTaskId: landingPageProposal.TaskId,
                    LandingPageTaskStatus: AgentTaskStatus.Revertida,
                    StagingUrl: null,
                    StagingDeploymentId: stagingDeployment.DeploymentId,
                    ProductionApprovalTaskId: null,
                    FailureReason: "O deploy em staging não ficou saudável.");
            }
        }
        catch (Exception)
        {
            await RevertIfPossibleAsync(landingPageProposal.TaskId, cancellationToken).ConfigureAwait(false);
            return Failed(landingPageProposal.TaskId, "Falha ao publicar a landing page em staging.");
        }

        await _agentTaskStore.TransitionAsync(
            landingPageProposal.TaskId, AgentTaskStatus.Concluida, cancellationToken)
            .ConfigureAwait(false);

        var payloadJson = JsonSerializer.Serialize(
            new { stagingDeploymentId = stagingDeployment.DeploymentId });

        var productionProposal = await _taskRiskGateway.ProposeActionAsync(
            new ProposeActionRequest(
                AgentName: AgentName,
                ActionKey: ActionRiskCatalog.HighRiskActions.DeployProducao,
                ActionDescription: $"Promover para produção: {plan.Headline} ({stagingDeployment.Url})",
                EstimatedCostTokens: 0,
                RollbackAction: "redeploy_commit_anterior",
                PayloadJson: payloadJson),
            cancellationToken).ConfigureAwait(false);

        return new GenerateLandingPageResult(
            LandingPageTaskId: landingPageProposal.TaskId,
            LandingPageTaskStatus: AgentTaskStatus.Concluida,
            StagingUrl: stagingDeployment.Url,
            StagingDeploymentId: stagingDeployment.DeploymentId,
            ProductionApprovalTaskId: productionProposal.TaskId);
    }

    public async Task<PromoteToProductionResult> PromoteToProductionAsync(
        long productionTaskId, string stagingDeploymentId, CancellationToken cancellationToken = default)
    {
        var task = await _agentTaskStore.GetByIdAsync(productionTaskId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"AgentTask '{productionTaskId}' não encontrada.");

        if (task.Status != AgentTaskStatus.Aprovada)
        {
            throw new InvalidOperationException(
                $"Só é permitido promover para produção uma tarefa Aprovada. Status atual: '{task.Status}'.");
        }

        await _agentTaskStore.TransitionAsync(productionTaskId, AgentTaskStatus.Executando, cancellationToken)
            .ConfigureAwait(false);

        var settings = await _tenantSettings.GetAsync(cancellationToken).ConfigureAwait(false);
        var previousProductionDeploymentId = settings.LastProductionDeploymentId;

        try
        {
            var productionDeployment = await _deploymentClient
                .PromoteToProductionAsync(settings.VercelProjectId, stagingDeploymentId, cancellationToken)
                .ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(productionDeployment.DeploymentId)
                || string.IsNullOrWhiteSpace(productionDeployment.Url))
            {
                throw new InvalidOperationException("A API de promoção devolveu um JSON inválido.");
            }

            var productionHealth = await _deploymentClient
                .CheckDeploymentAsync(productionDeployment.DeploymentId, cancellationToken)
                .ConfigureAwait(false);

            if (!productionHealth.IsHealthy || productionDeployment.Status != DeploymentStatus.Healthy)
            {
                throw new InvalidOperationException("A produção não ficou saudável após a promoção.");
            }

            await _tenantSettings.SetLastProductionDeploymentIdAsync(
                productionDeployment.DeploymentId, cancellationToken).ConfigureAwait(false);

            var payloadJson = JsonSerializer.Serialize(new
            {
                stagingDeploymentId,
                productionDeploymentId = productionDeployment.DeploymentId,
                productionUrl = productionDeployment.Url,
            });
            await _agentTaskStore.UpdatePayloadJsonAsync(productionTaskId, payloadJson, cancellationToken)
                .ConfigureAwait(false);

            await _agentTaskStore.TransitionAsync(productionTaskId, AgentTaskStatus.Concluida, cancellationToken)
                .ConfigureAwait(false);

            return new PromoteToProductionResult(AgentTaskStatus.Concluida, productionDeployment.Url);
        }
        catch
        {
            if (!string.IsNullOrWhiteSpace(previousProductionDeploymentId))
            {
                await _deploymentClient.RollbackToPreviousAsync(
                    settings.VercelProjectId, previousProductionDeploymentId, cancellationToken)
                    .ConfigureAwait(false);
            }

            await _agentTaskStore.TransitionAsync(productionTaskId, AgentTaskStatus.Revertida, cancellationToken)
                .ConfigureAwait(false);

            return new PromoteToProductionResult(AgentTaskStatus.Revertida, ProductionUrl: null);
        }
    }

    private async Task<LandingPagePlan> PlanLandingPageAsync(
        string tenantId, long taskId, string businessDescription, CancellationToken cancellationToken)
    {
        const string systemPrompt =
            "Você é o Agente de Aquisição de um SaaS que gera landing pages para pequenos negócios. " +
            "Dada a descrição de um negócio, gere uma landing page completa em HTML, com um headline " +
            "forte na primeira linha, seguido de '---', seguido do HTML completo da página.";

        var runtimeResult = await _agentRuntime.ExecuteAsync(
            new AgentRuntimeRequest(
                TaskId: taskId,
                AgentName: AgentName,
                TenantId: tenantId,
                Complexity: ActivityComplexity.Planning,
                SystemPrompt: systemPrompt,
                UserMessage: businessDescription),
            cancellationToken).ConfigureAwait(false);

        var parts = runtimeResult.Text.Split(
            separator: "---", count: 2, options: StringSplitOptions.TrimEntries);

        var headline = parts.Length > 0 ? parts[0] : "Landing page gerada";
        var html = parts.Length > 1 ? parts[1] : runtimeResult.Text;

        return new LandingPagePlan(headline, html);
    }

    private async Task RevertIfPossibleAsync(long taskId, CancellationToken cancellationToken)
    {
        var task = await _agentTaskStore.GetByIdAsync(taskId, cancellationToken).ConfigureAwait(false);
        if (task is null || AgentTaskStateMachine.IsTerminal(task.Status))
        {
            return;
        }

        if (AgentTaskStateMachine.CanTransition(task.Status, AgentTaskStatus.Revertida))
        {
            await _agentTaskStore.TransitionAsync(taskId, AgentTaskStatus.Revertida, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static GenerateLandingPageResult Failed(long taskId, string reason)
        => new(
            LandingPageTaskId: taskId,
            LandingPageTaskStatus: AgentTaskStatus.Revertida,
            StagingUrl: null,
            StagingDeploymentId: null,
            ProductionApprovalTaskId: null,
            FailureReason: reason);
}
