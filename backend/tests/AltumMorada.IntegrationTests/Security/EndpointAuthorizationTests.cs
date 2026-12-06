using AltumMorada.API.Auth;
using AltumMorada.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AltumMorada.IntegrationTests.Security;

/// <summary>
/// Revisão de segurança (Fase 8): todo endpoint exige uma permissão (<see cref="RequirePermissionAttribute"/>), salvo as
/// exceções listadas e justificadas aqui. Um endpoint novo sem permissão faz este teste falhar até ser revisado.
/// </summary>
public class EndpointAuthorizationTests(ApiFactory factory)
{
    /// <summary>Públicos: autenticação e health checks.</summary>
    private static readonly HashSet<string> Anonymous =
    [
        "GET /api/auth/csrf",
        "POST /api/auth/login",
        "POST /api/auth/refresh",
        "POST /api/auth/logout",
        "ANY /api/health/live",
        "ANY /api/health/ready",
    ];

    /// <summary>Somente autenticação: dados do próprio usuário ou seções filtradas por permissão na Application.</summary>
    private static readonly HashSet<string> AuthenticatedOnly =
    [
        "GET /api/auth/me",
        "POST /api/auth/change-password",
        "GET /api/auth/sessions",
        "DELETE /api/auth/sessions/{sessionId:guid}",
        "GET /api/dashboard",           // cada seção exige a permissão do módulo (DashboardService)
        "GET /api/settings/company",    // cabeçalho de impressão (ADR 2026-12-06)
    ];

    [Fact]
    public void Every_endpoint_requires_a_permission_or_is_a_reviewed_exception()
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith("/api/openapi", StringComparison.Ordinal) != true)
            .Select(e => (Key: Key(e), Endpoint: e)).ToList();
        Assert.NotEmpty(endpoints);

        var problems = new List<string>();
        foreach (var (key, endpoint) in endpoints)
        {
            var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            var permissions = endpoint.Metadata.GetOrderedMetadata<RequirePermissionAttribute>();
            if (anonymous)
            {
                if (!Anonymous.Contains(key)) problems.Add($"anônimo não revisado: {key}");
            }
            else if (permissions.Count == 0 && !AuthenticatedOnly.Contains(key))
            {
                problems.Add($"sem permissão: {key}");
            }
            else if (permissions.Count > 0 && AuthenticatedOnly.Contains(key))
            {
                problems.Add($"lista de exceções desatualizada (já exige permissão): {key}");
            }
        }

        var known = endpoints.Select(e => e.Key).ToHashSet();
        problems.AddRange(Anonymous.Concat(AuthenticatedOnly).Where(k => !known.Contains(k)).Select(k => $"exceção sem endpoint: {k}"));
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Order()));
    }

    private static string Key(RouteEndpoint e)
    {
        var method = e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.FirstOrDefault() ?? "ANY";
        return $"{method} /{e.RoutePattern.RawText!.TrimStart('/')}";
    }
}
