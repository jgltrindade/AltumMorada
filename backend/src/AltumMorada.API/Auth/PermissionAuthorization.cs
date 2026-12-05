using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace AltumMorada.API.Auth;

/// <summary>Exige a permissão informada (além de autenticação e senha não pendente de troca).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute(string permission) : AuthorizeAttribute(PolicyPrefix + permission)
{
    public const string PolicyPrefix = "perm:";
}

public static class AuthPolicies
{
    /// <summary>Usuário autenticado, mesmo com troca de senha pendente (me, troca de senha, logout, sessões).</summary>
    public const string AllowPasswordChangePending = "allow-password-change-pending";
}

/// <summary>Bloqueia usuários com troca de senha obrigatória pendente.</summary>
public sealed class PasswordChangedRequirement : IAuthorizationRequirement;

public sealed class PasswordChangedHandler : AuthorizationHandler<PasswordChangedRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PasswordChangedRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated == true && context.User.FindFirst(AltumClaims.MustChangePassword)?.Value != "true")
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

/// <summary>Cria políticas "perm:{codigo}" sob demanda.</summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith(RequirePermissionAttribute.PolicyPrefix, StringComparison.Ordinal))
            return await base.GetPolicyAsync(policyName);

        var permission = policyName[RequirePermissionAttribute.PolicyPrefix.Length..];
        return new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new PasswordChangedRequirement())
            .RequireClaim(AltumClaims.Permission, permission)
            .Build();
    }
}
