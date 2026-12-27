using System.Text.Json;
using AutonomiaSaaS.Modules.AcquisitionAgent.Domain;
using AutonomiaSaaS.Modules.AcquisitionAgent.Services;
using AutonomiaSaaS.Modules.AcquisitionAgent.ViewModels;
using AutonomiaSaaS.Modules.BusinessCore.Domain;
using AutonomiaSaaS.Modules.BusinessCore.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using OrchardCore.Environment.Shell;

namespace AutonomiaSaaS.Modules.AcquisitionAgent.Controllers;

/// <summary>
/// Endpoint que fecha o critério de sucesso da Fase 1 (seção 10 do documento
/// de arquitetura): "usuário descreve o negócio → recebe uma landing page
/// publicada e funcional sem tocar em código". Diferente de ApprovalController
/// (módulo RiskGate), este NÃO tem [Admin] — é para o usuário final do SaaS,
/// não para um administrador da plataforma.
/// </summary>
[Authorize]
public sealed class LandingPageController : Controller
{
    private readonly IAcquisitionAgentOrchestrator _orchestrator;
    private readonly IAgentTaskStore _agentTaskStore;
    private readonly ShellSettings _shellSettings;
    private readonly ILogger<LandingPageController> _logger;

    public LandingPageController(
        IAcquisitionAgentOrchestrator orchestrator,
        IAgentTaskStore agentTaskStore,
        ShellSettings shellSettings,
        ILogger<LandingPageController> logger)
    {
        _orchestrator = orchestrator;
        _agentTaskStore = agentTaskStore;
        _shellSettings = shellSettings;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Index() => View(new BusinessDescriptionInputViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(BusinessDescriptionInputViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(nameof(Index), model);
        }

        GenerateLandingPageResult result;
        try
        {
            result = await _orchestrator.GenerateLandingPageAsync(
                _shellSettings.Name, model.BusinessDescription);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao gerar landing page para o tenant {TenantName}.", _shellSettings.Name);
            ModelState.AddModelError(
                string.Empty, "Não foi possível gerar a landing page agora. Tente novamente em instantes.");
            return View(nameof(Index), model);
        }

        var viewModel = new GenerateLandingPageResultViewModel
        {
            LandingPageTaskId = result.LandingPageTaskId,
            LandingPageTaskStatus = result.LandingPageTaskStatus,
            StagingUrl = result.StagingUrl,
            ProductionApprovalTaskId = result.ProductionApprovalTaskId,
            FailureReason = result.FailureReason,
        };

        return View("Result", viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> Status(long productionTaskId, string? stagingUrl)
    {
        var task = await _agentTaskStore.GetByIdAsync(productionTaskId);
        if (task is null)
        {
            return NotFound();
        }

        string? productionUrl = null;
        if (!string.IsNullOrWhiteSpace(task.PayloadJson))
        {
            try
            {
                using var document = JsonDocument.Parse(task.PayloadJson);
                if (document.RootElement.TryGetProperty("productionUrl", out var urlProperty))
                {
                    productionUrl = urlProperty.GetString();
                }
            }
            catch (JsonException)
            {
                productionUrl = null;
            }
        }

        var viewModel = new GenerateLandingPageResultViewModel
        {
            LandingPageTaskId = productionTaskId,
            LandingPageTaskStatus = AgentTaskStatus.Concluida,
            StagingUrl = stagingUrl,
            ProductionApprovalTaskId = productionTaskId,
            ProductionUrl = productionUrl,
            ProductionTaskStatus = task.Status,
        };

        return View("Result", viewModel);
    }
}
