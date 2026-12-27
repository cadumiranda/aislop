using OrchardCore.Entities;
using OrchardCore.Settings;

namespace AutonomiaSaaS.Modules.AcquisitionAgent.Settings;

public sealed class SiteAcquisitionAgentTenantSettings : IAcquisitionAgentTenantSettings
{
    private readonly ISiteService _siteService;

    public SiteAcquisitionAgentTenantSettings(ISiteService siteService)
    {
        _siteService = siteService;
    }

    public async Task<AcquisitionAgentSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        var site = await _siteService.GetSiteSettingsAsync();
        var settings = site.GetOrCreate<AcquisitionAgentSettings>();

        if (string.IsNullOrWhiteSpace(settings.VercelProjectId))
        {
            settings.VercelProjectId = "autonomia-saas";
        }

        if (settings.MaxAiCostUsdPerTask <= 0)
        {
            settings.MaxAiCostUsdPerTask = 1.00m;
        }

        return settings;
    }

    public async Task SetLastProductionDeploymentIdAsync(
        string? deploymentId, CancellationToken cancellationToken = default)
    {
        var site = await _siteService.LoadSiteSettingsAsync();
        site.Alter<AcquisitionAgentSettings>(settings => settings.LastProductionDeploymentId = deploymentId);
        await _siteService.UpdateSiteSettingsAsync(site);
    }
}
