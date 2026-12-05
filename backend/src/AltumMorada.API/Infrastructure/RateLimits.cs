using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace AltumMorada.API.Infrastructure;

public static class RateLimits
{
    public const string Login = "login";
    public const string Refresh = "refresh";

    /// <summary>Limites por IP e por minuto (configuráveis em RateLimits:LoginPerMinute / RefreshPerMinute).</summary>
    public static IServiceCollection AddAltumRateLimits(this IServiceCollection services)
    {
        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>().Configure<IConfiguration>((options, configuration) =>
        {
            var loginPerMinute = configuration.GetValue("RateLimits:LoginPerMinute", 10);
            var refreshPerMinute = configuration.GetValue("RateLimits:RefreshPerMinute", 60);
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Login, ctx => Partition(ctx, loginPerMinute));
            options.AddPolicy(Refresh, ctx => Partition(ctx, refreshPerMinute));
        });
        return services;
    }

    private static RateLimitPartition<string> Partition(HttpContext ctx, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });
}
