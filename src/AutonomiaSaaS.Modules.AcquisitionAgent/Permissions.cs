using OrchardCore.Security.Permissions;

namespace AutonomiaSaaS.Modules.AcquisitionAgent;

public static class AcquisitionAgentPermissions
{
    public static readonly Permission ManageAcquisitionAgentSettings = new(
        "ManageAcquisitionAgentSettings",
        "Gerenciar projeto Vercel e teto de custo de IA");
}

public sealed class Permissions : IPermissionProvider
{
    private static readonly IReadOnlyList<Permission> AllPermissions =
    [
        AcquisitionAgentPermissions.ManageAcquisitionAgentSettings,
    ];

    public Task<IEnumerable<Permission>> GetPermissionsAsync()
        => Task.FromResult<IEnumerable<Permission>>(AllPermissions);

    public IEnumerable<PermissionStereotype> GetDefaultStereotypes()
    {
        yield return new PermissionStereotype
        {
            Name = "Administrator",
            Permissions = AllPermissions,
        };
    }
}
