using AutonomiaSaaS.Modules.AcquisitionAgent.Settings;
using Microsoft.Extensions.Localization;
using OrchardCore.Navigation;

namespace AutonomiaSaaS.Modules.AcquisitionAgent;

public sealed class AdminMenu : INavigationProvider
{
    private readonly IStringLocalizer S;

    public AdminMenu(IStringLocalizer<AdminMenu> localizer)
    {
        S = localizer;
    }

    public ValueTask BuildNavigationAsync(string name, NavigationBuilder builder)
    {
        if (!string.Equals(name, "admin", StringComparison.OrdinalIgnoreCase))
        {
            return ValueTask.CompletedTask;
        }

        builder.Add(S["Autonomia SaaS"], autonomiaSaas => autonomiaSaas
            .Add(S["Landing page"], "2", settings => settings
                .Action("Index", "Admin", new { area = "OrchardCore.Settings", groupId = AcquisitionAgentSettingsDisplayDriver.GroupId })
                .Permission(AcquisitionAgentPermissions.ManageAcquisitionAgentSettings)
                .LocalNav()));

        builder.Add(S["Settings"], settings => settings
            .Add(S["Landing page"], S["Landing page"].PrefixPosition(), entry => entry
                .Action("Index", "Admin", new { area = "OrchardCore.Settings", groupId = AcquisitionAgentSettingsDisplayDriver.GroupId })
                .Permission(AcquisitionAgentPermissions.ManageAcquisitionAgentSettings)
                .LocalNav()));

        return ValueTask.CompletedTask;
    }
}
