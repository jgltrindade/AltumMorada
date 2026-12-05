using AltumMorada.Domain.Security;

namespace AltumMorada.UnitTests.Security;

public class PermissionCatalogTests
{
    [Fact]
    public void Permission_codes_are_unique()
    {
        var codes = Permissions.All.Select(p => p.Code).ToList();
        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    [Fact]
    public void Default_roles_only_reference_existing_permissions()
    {
        var codes = Permissions.All.Select(p => p.Code).ToHashSet();
        foreach (var (role, permissions) in SystemRoles.DefaultPermissions)
            Assert.All(permissions, p => Assert.True(codes.Contains(p), $"{role}: {p} não existe"));
    }

    [Fact]
    public void All_system_roles_have_description_and_defaults()
    {
        string[] roles = [SystemRoles.Administrator, SystemRoles.Manager, SystemRoles.Broker, SystemRoles.Assistant];
        Assert.All(roles, r => Assert.True(SystemRoles.Descriptions.ContainsKey(r)));
        Assert.All(roles, r => Assert.NotEmpty(SystemRoles.DefaultPermissions[r]));
    }

    [Fact]
    public void Administrator_manages_users_roles_and_settings()
    {
        var admin = SystemRoles.DefaultPermissions[SystemRoles.Administrator];
        Assert.Contains(Permissions.UsersManage, admin);
        Assert.Contains(Permissions.RolesManage, admin);
        Assert.Contains(Permissions.SettingsManage, admin);
        Assert.DoesNotContain(Permissions.PresenceConfirm, admin); // presença é exclusiva de corretores
    }

    [Fact]
    public void Manager_does_not_manage_users_roles_or_settings()
    {
        var manager = SystemRoles.DefaultPermissions[SystemRoles.Manager];
        Assert.DoesNotContain(Permissions.UsersManage, manager);
        Assert.DoesNotContain(Permissions.RolesManage, manager);
        Assert.DoesNotContain(Permissions.SettingsManage, manager);
        Assert.Contains(Permissions.PaymentsReverse, manager);
        Assert.Contains(Permissions.AdjustmentsApprove, manager);
    }

    [Fact]
    public void Broker_has_no_financial_or_administrative_permissions()
    {
        var broker = SystemRoles.DefaultPermissions[SystemRoles.Broker];
        string[] forbidden =
        [
            Permissions.UsersManage, Permissions.UsersRead, Permissions.OwnersBankRead, Permissions.ChargesGenerate,
            Permissions.PaymentsRegister, Permissions.PaymentsReverse, Permissions.TransfersApprove, Permissions.ReportsFinancial,
            Permissions.AuditRead,
        ];
        Assert.All(forbidden, p => Assert.DoesNotContain(p, broker));
        Assert.Contains(Permissions.PresenceConfirm, broker);
    }

    [Fact]
    public void Assistant_cannot_reverse_payments_or_approve()
    {
        var assistant = SystemRoles.DefaultPermissions[SystemRoles.Assistant];
        string[] forbidden = [Permissions.PaymentsReverse, Permissions.ChargesCancel, Permissions.AdjustmentsApprove, Permissions.TransfersApprove];
        Assert.All(forbidden, p => Assert.DoesNotContain(p, assistant));
        Assert.Contains(Permissions.PaymentsRegister, assistant);
    }
}
