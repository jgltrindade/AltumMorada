using AltumMorada.Domain.Common;
using AltumMorada.Domain.Security;

namespace AltumMorada.UnitTests.Security;

public class UserTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

    private static User NewUser() => new("Maria", " Maria@Exemplo.com ", "hash", mustChangePassword: false, Now);

    [Fact]
    public void Email_is_trimmed_lowercased_and_normalized()
    {
        var user = NewUser();
        Assert.Equal("maria@exemplo.com", user.Email);
        Assert.Equal("MARIA@EXEMPLO.COM", user.NormalizedEmail);
    }

    [Fact]
    public void Locks_out_after_max_failed_attempts_and_unlocks_after_duration()
    {
        var user = NewUser();
        for (var i = 0; i < 4; i++) user.RegisterFailedLogin(Now, 5, TimeSpan.FromMinutes(15));
        Assert.False(user.IsLockedOut(Now));

        user.RegisterFailedLogin(Now, 5, TimeSpan.FromMinutes(15));
        Assert.True(user.IsLockedOut(Now));
        Assert.True(user.IsLockedOut(Now.AddMinutes(14)));
        Assert.False(user.IsLockedOut(Now.AddMinutes(15)));
    }

    [Fact]
    public void Successful_login_resets_failed_counter()
    {
        var user = NewUser();
        user.RegisterFailedLogin(Now, 5, TimeSpan.FromMinutes(15));
        user.RegisterSuccessfulLogin(Now);
        Assert.Equal(0, user.FailedLoginCount);
        Assert.Equal(Now, user.LastLoginAt);
    }

    [Fact]
    public void Setting_password_clears_lockout()
    {
        var user = NewUser();
        for (var i = 0; i < 5; i++) user.RegisterFailedLogin(Now, 5, TimeSpan.FromMinutes(15));
        user.SetPasswordHash("novo", mustChange: true, Now);
        Assert.False(user.IsLockedOut(Now));
        Assert.True(user.MustChangePassword);
    }

    [Fact]
    public void Deactivate_and_activate_preserve_history()
    {
        var user = NewUser();
        user.Deactivate(Now);
        Assert.False(user.IsActive);
        Assert.Equal(Now, user.DeactivatedAt);
        user.Activate();
        Assert.True(user.IsActive);
        Assert.Null(user.DeactivatedAt);
    }

    [Fact]
    public void User_must_keep_at_least_one_role()
    {
        var user = NewUser();
        var ex = Assert.Throws<BusinessRuleException>(() => user.SetRoles([]));
        Assert.Equal("users.role_required", ex.Code);
    }

    [Fact]
    public void SetRoles_replaces_roles_without_duplicates()
    {
        var user = NewUser();
        user.SetRoles([1, 2, 2]);
        Assert.Equal([1L, 2L], user.Roles.Select(r => r.RoleId).Order());
        user.SetRoles([2, 3]);
        Assert.Equal([2L, 3L], user.Roles.Select(r => r.RoleId).Order());
    }
}
