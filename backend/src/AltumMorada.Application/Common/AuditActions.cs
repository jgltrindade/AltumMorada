namespace AltumMorada.Application.Common;

public static class AuditActions
{
    public const string Create = "Create";
    public const string Update = "Update";
    public const string Login = "Login";
    public const string LoginFailed = "LoginFailed";
    public const string Logout = "Logout";
    public const string RefreshTokenReuse = "RefreshTokenReuse";
    public const string SessionRevoked = "SessionRevoked";
    public const string PasswordChanged = "PasswordChanged";
    public const string PasswordReset = "PasswordReset";
    public const string UserActivated = "UserActivated";
    public const string UserDeactivated = "UserDeactivated";
    public const string RolePermissionsChanged = "RolePermissionsChanged";
}
