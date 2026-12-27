using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using OrchardCore.DisplayManagement.Entities;
using OrchardCore.DisplayManagement.Handlers;
using OrchardCore.DisplayManagement.Views;
using OrchardCore.Settings;

namespace AutonomiaSaaS.Modules.AcquisitionAgent.Settings;

public sealed class AcquisitionAgentSettingsDisplayDriver : SiteDisplayDriver<AcquisitionAgentSettings>
{
    public const string GroupId = "acquisition-agent";

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IAuthorizationService _authorizationService;

    protected override string SettingsGroupId => GroupId;

    public AcquisitionAgentSettingsDisplayDriver(
        IHttpContextAccessor httpContextAccessor,
        IAuthorizationService authorizationService)
    {
        _httpContextAccessor = httpContextAccessor;
        _authorizationService = authorizationService;
    }

    public override async Task<IDisplayResult> EditAsync(
        ISite site, AcquisitionAgentSettings settings, BuildEditorContext context)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (!await _authorizationService.AuthorizeAsync(user, AcquisitionAgentPermissions.ManageAcquisitionAgentSettings))
        {
            return null!;
        }

        return Initialize<AcquisitionAgentSettingsViewModel>("AcquisitionAgentSettings_Edit", model =>
        {
            model.VercelProjectId = settings.VercelProjectId;
            model.MaxAiCostUsdPerTask = settings.MaxAiCostUsdPerTask <= 0 ? 1.00m : settings.MaxAiCostUsdPerTask;
        }).Location("Content:5")
        .OnGroup(SettingsGroupId);
    }

    public override async Task<IDisplayResult> UpdateAsync(
        ISite site, AcquisitionAgentSettings settings, UpdateEditorContext context)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (!await _authorizationService.AuthorizeAsync(user, AcquisitionAgentPermissions.ManageAcquisitionAgentSettings))
        {
            return null!;
        }

        var model = new AcquisitionAgentSettingsViewModel();
        await context.Updater.TryUpdateModelAsync(model, Prefix);

        settings.VercelProjectId = string.IsNullOrWhiteSpace(model.VercelProjectId)
            ? "autonomia-saas"
            : model.VercelProjectId.Trim();
        settings.MaxAiCostUsdPerTask = model.MaxAiCostUsdPerTask <= 0 ? 1.00m : model.MaxAiCostUsdPerTask;

        return await EditAsync(site, settings, context);
    }
}
