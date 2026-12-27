using AutonomiaSaaS.Modules.AcquisitionAgent.Domain;
using AutonomiaSaaS.Modules.AcquisitionAgent.Services;
using AutonomiaSaaS.Modules.BusinessCore.Domain;
using AutonomiaSaaS.Modules.RiskGate.Domain;
using Xunit;

namespace AutonomiaSaaS.Modules.AcquisitionAgent.Tests;

public class AcquisitionAgentOrchestratorTests
{
    private const string FakeModelResponse =
        "Sua cafeteria, do jeito que você sempre sonhou\n---\n<html><body>Landing page</body></html>";

    private static (AcquisitionAgentOrchestrator orchestrator, FakeAgentRuntime runtime,
        FakeTaskRiskGateway gateway, FakeAgentTaskStore store, FakeDeploymentClient deployment,
        FakeCostLogger costLogger, FakeTenantSettings settings) BuildOrchestrator()
    {
        var runtime = new FakeAgentRuntime(FakeModelResponse);
        var store = new FakeAgentTaskStore();
        var gateway = new FakeTaskRiskGateway(store);
        var deployment = new FakeDeploymentClient();
        var costLogger = new FakeCostLogger();
        var settings = new FakeTenantSettings();
        var orchestrator = new AcquisitionAgentOrchestrator(
            runtime, gateway, store, deployment, costLogger, settings);
        return (orchestrator, runtime, gateway, store, deployment, costLogger, settings);
    }

    [Fact]
    public async Task GenerateLandingPageAsync_StagingSaudavel_ConcluiTarefaDeBaixoRiscoEProdePromocao()
    {
        var (orchestrator, runtime, gateway, store, deployment, costLogger, _) = BuildOrchestrator();

        var result = await orchestrator.GenerateLandingPageAsync("tenant_a", "Uma cafeteria em Botafogo");

        Assert.Equal("Uma cafeteria em Botafogo", runtime.LastRequest!.UserMessage);
        Assert.Equal(AgentRuntime.ModelRouting.ActivityComplexity.Planning, runtime.LastRequest.Complexity);
        Assert.Equal(result.LandingPageTaskId, runtime.LastRequest.TaskId);
        Assert.Contains(result.LandingPageTaskId, costLogger.RequestedTaskIds);

        Assert.Equal(2, gateway.Calls.Count);
        Assert.Equal(ActionRiskCatalog.LowRiskActions.GerarVariacaoLandingPage, gateway.Calls[0].ActionKey);
        Assert.Equal(ActionRiskCatalog.HighRiskActions.DeployProducao, gateway.Calls[1].ActionKey);

        Assert.Equal(AgentTaskStatus.Concluida, result.LandingPageTaskStatus);
        Assert.Equal(AgentTaskStatus.Concluida, store.AllTasks[result.LandingPageTaskId].Status);

        Assert.NotNull(result.ProductionApprovalTaskId);
        Assert.Equal("https://staging.example.com", result.StagingUrl);

        Assert.NotNull(deployment.LastStagingRequest);
        Assert.Equal("tenant-project", deployment.LastStagingRequest!.ProjectId);
        Assert.Equal("sua-cafeteria-do-jeito-que-voce-sempre-sonhou", deployment.LastStagingRequest.DeploymentName);
        Assert.Equal("<html><body>Landing page</body></html>", deployment.LastStagingRequest.Files["index.html"]);
    }

    [Fact]
    public async Task GenerateLandingPageAsync_StagingSaudavel_NuncaPromoveParaProducaoSemAprovacao()
    {
        var (orchestrator, _, _, store, _, _, _) = BuildOrchestrator();

        var result = await orchestrator.GenerateLandingPageAsync("tenant_a", "Uma cafeteria em Botafogo");

        var productionTask = store.AllTasks[result.ProductionApprovalTaskId!.Value];
        Assert.Equal(AgentTaskStatus.AguardandoAprovacao, productionTask.Status);
    }

    [Fact]
    public async Task GenerateLandingPageAsync_StagingNaoSaudavel_ReverteTarefaENaoProdePromocao()
    {
        var (orchestrator, _, gateway, store, deployment, _, _) = BuildOrchestrator();
        deployment.StagingHealthAfterDeploy = DeploymentStatus.Unhealthy;

        var result = await orchestrator.GenerateLandingPageAsync("tenant_a", "Uma cafeteria em Botafogo");

        Assert.Equal(AgentTaskStatus.Revertida, result.LandingPageTaskStatus);
        Assert.Null(result.ProductionApprovalTaskId);
        Assert.Null(result.StagingUrl);

        Assert.Single(gateway.Calls);
        Assert.Equal(AgentTaskStatus.Revertida, store.AllTasks[result.LandingPageTaskId].Status);
    }

    [Fact]
    public async Task GenerateLandingPageAsync_ExcecaoNoStaging_NaoDeixaTarefaEmAutoExecutando()
    {
        var (orchestrator, _, _, store, deployment, _, _) = BuildOrchestrator();
        deployment.ThrowOnStaging = true;

        var result = await orchestrator.GenerateLandingPageAsync("tenant_a", "Uma cafeteria em Botafogo");

        Assert.Equal(AgentTaskStatus.Revertida, result.LandingPageTaskStatus);
        Assert.Equal(AgentTaskStatus.Revertida, store.AllTasks[result.LandingPageTaskId].Status);
        Assert.Null(result.ProductionApprovalTaskId);
    }

    [Fact]
    public async Task GenerateLandingPageAsync_CustoAcimaDoTeto_ReverteTarefaENaoFazDeploy()
    {
        var (orchestrator, _, gateway, store, deployment, costLogger, settings) = BuildOrchestrator();
        settings.Settings.MaxAiCostUsdPerTask = 0.10m;
        costLogger.CostForTask = 0.50m;

        var result = await orchestrator.GenerateLandingPageAsync("tenant_a", "Uma cafeteria em Botafogo");

        Assert.Equal(AgentTaskStatus.Revertida, result.LandingPageTaskStatus);
        Assert.Contains("teto", result.FailureReason, StringComparison.OrdinalIgnoreCase);
        Assert.Null(deployment.LastStagingRequest);
        Assert.Single(gateway.Calls);
        Assert.Equal(AgentTaskStatus.Revertida, store.AllTasks[result.LandingPageTaskId].Status);
    }

    [Fact]
    public async Task PromoteToProductionAsync_TarefaNaoAprovada_LancaExcecaoENuncaChamaDeploy()
    {
        var (orchestrator, _, _, store, deployment, _, _) = BuildOrchestrator();
        store.Seed(1, AgentTaskStatus.AguardandoAprovacao);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => orchestrator.PromoteToProductionAsync(1, "staging_dep_1"));

        Assert.False(deployment.RollbackCalled);
    }

    [Fact]
    public async Task PromoteToProductionAsync_TarefaAprovadaEDeploySaudavel_ConcluiComUrlDeProducao()
    {
        var (orchestrator, _, _, store, deployment, _, settings) = BuildOrchestrator();
        store.Seed(1, AgentTaskStatus.Aprovada);

        var result = await orchestrator.PromoteToProductionAsync(1, "staging_dep_1");

        Assert.Equal(AgentTaskStatus.Concluida, result.FinalStatus);
        Assert.Equal("https://producao.example.com", result.ProductionUrl);
        Assert.Equal(AgentTaskStatus.Concluida, store.AllTasks[1].Status);
        Assert.Equal("tenant-project", deployment.LastPromoteProjectId);
        Assert.Equal("prod_dep_1", settings.Settings.LastProductionDeploymentId);
        Assert.Contains("productionUrl", store.AllTasks[1].PayloadJson);
    }

    [Fact]
    public async Task PromoteToProductionAsync_DeployLancaExcecao_ChamaRollbackEMarcaRevertida()
    {
        var (orchestrator, _, _, store, deployment, _, _) = BuildOrchestrator();
        store.Seed(1, AgentTaskStatus.Aprovada);
        deployment.ThrowOnPromote = true;

        var result = await orchestrator.PromoteToProductionAsync(1, "staging_dep_1");

        Assert.Equal(AgentTaskStatus.Revertida, result.FinalStatus);
        Assert.Null(result.ProductionUrl);
        Assert.True(deployment.RollbackCalled);
        Assert.Equal("prod_prev_1", deployment.LastRollbackDeploymentId);
        Assert.Equal("tenant-project", deployment.LastRollbackProjectId);
        Assert.Equal(AgentTaskStatus.Revertida, store.AllTasks[1].Status);
    }

    [Fact]
    public async Task PromoteToProductionAsync_DeploySobeMasFicaUnhealthy_ChamaRollbackEMarcaRevertida()
    {
        var (orchestrator, _, _, store, deployment, _, _) = BuildOrchestrator();
        store.Seed(1, AgentTaskStatus.Aprovada);
        deployment.ProductionHealthAfterPromote = DeploymentStatus.Unhealthy;

        var result = await orchestrator.PromoteToProductionAsync(1, "staging_dep_1");

        Assert.Equal(AgentTaskStatus.Revertida, result.FinalStatus);
        Assert.True(deployment.RollbackCalled);
        Assert.Equal("prod_prev_1", deployment.LastRollbackDeploymentId);
    }

    [Fact]
    public async Task PromoteToProductionAsync_TarefaInexistente_LancaExcecao()
    {
        var (orchestrator, _, _, _, _, _, _) = BuildOrchestrator();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => orchestrator.PromoteToProductionAsync(1, "staging_dep_1"));
    }
}
