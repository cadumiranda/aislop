using AutonomiaSaaS.Modules.AcquisitionAgent.Logging;
using AutonomiaSaaS.Modules.AcquisitionAgent.Services;
using AutonomiaSaaS.Modules.AcquisitionAgent.Settings;
using AutonomiaSaaS.Modules.AcquisitionAgent.VercelDeployment;
using AutonomiaSaaS.Modules.AcquisitionAgent.VercelDeployment.Configuration;
using AutonomiaSaaS.Modules.AcquisitionAgent.VercelDeployment.Http;
using AutonomiaSaaS.Modules.BusinessCore.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.DisplayManagement.Handlers;
using OrchardCore.Modules;
using OrchardCore.Navigation;
using OrchardCore.Security.Permissions;

namespace AutonomiaSaaS.Modules.AcquisitionAgent;

public sealed class Startup : StartupBase
{
    private readonly IConfiguration _configuration;

    public Startup(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddScoped<IAcquisitionAgentOrchestrator, AcquisitionAgentOrchestrator>();
        services.AddScoped<IApprovedTaskExecutor, AcquisitionAgentApprovedTaskExecutor>();
        services.AddScoped<INavigationProvider, MainMenu>();
        services.AddScoped<INavigationProvider, AdminMenu>();
        services.AddScoped<IPermissionProvider, Permissions>();
        services.AddScoped<IAcquisitionAgentTenantSettings, SiteAcquisitionAgentTenantSettings>();
        services.AddSiteDisplayDriver<AcquisitionAgentSettingsDisplayDriver>();

        var vercelOptions = new VercelApiOptions();
        _configuration.GetSection("Vercel").Bind(vercelOptions);
        services.AddSingleton(vercelOptions);

        services.AddTransient<VercelAuthenticationHandler>();

        if (!vercelOptions.UseFake)
        {
            services.AddHttpClient<IDeploymentClient, VercelDeploymentClient>()
                .AddHttpMessageHandler<VercelAuthenticationHandler>();
        }
        else
        {
            services.AddScoped<IDeploymentClient, FakeDeploymentClient>();
        }

        services.AddScoped<IModularTenantEvents, MyStartupTaskService>();
    }
}
