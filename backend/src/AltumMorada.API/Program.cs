using AltumMorada.API.Auth;
using AltumMorada.API.Infrastructure;
using AltumMorada.Application;
using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Auth;
using AltumMorada.Infrastructure;
using AltumMorada.Infrastructure.Persistence;
using AltumMorada.Infrastructure.Seeding;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

// Health check do container (a imagem aspnet não tem curl): `dotnet AltumMorada.API.dll --healthcheck`.
if (args.Contains("--healthcheck"))
{
    var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS")?.Split(';')[0] ?? "8080";
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
    try { return (await http.GetAsync($"http://127.0.0.1:{port}/api/health/ready")).IsSuccessStatusCode ? 0 : 1; }
    catch { return 1; }
}

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddAltumEnvironment(builder.Environment);
builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false); // não anunciar o servidor (o Nginx também usa server_tokens off)

// ---------- Serviços ----------
builder.Services.AddOptions<AuthOptions>().Bind(builder.Configuration.GetSection(AuthOptions.Section))
    .Validate(o => o.SigningKey.Length >= 64, "Auth:SigningKey (JWT_SIGNING_KEY) deve ter ao menos 64 caracteres.")
    .Validate(o => o.SecureCookies || builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"),
        "Auth:SecureCookies=false só é permitido em desenvolvimento.")
    .ValidateOnStart();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddSingleton<ITokenService, JwtTokenService>();
builder.Services.AddSingleton<AuthCookies>();
builder.Services.AddScoped<SessionValidator>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<AuthOptions>>((jwt, auth) =>
    {
        var opt = auth.Value;
        jwt.MapInboundClaims = false;
        jwt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = opt.Issuer,
            ValidAudience = opt.Audience,
            IssuerSigningKey = JwtTokenService.SigningKey(opt),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = AltumClaims.Name,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
        jwt.Events = new JwtBearerEvents
        {
            // Token somente via cookie HttpOnly; cabeçalho Authorization não é aceito.
            OnMessageReceived = ctx =>
            {
                var token = ctx.Request.Cookies[AuthCookies.AccessToken];
                if (string.IsNullOrEmpty(token)) ctx.NoResult(); // impede o fallback para o cabeçalho Authorization
                else ctx.Token = token;
                return Task.CompletedTask;
            },
            OnTokenValidated = async ctx =>
            {
                var principal = ctx.Principal!;
                if (!long.TryParse(principal.FindFirst(AltumClaims.UserId)?.Value, out var userId) ||
                    !Guid.TryParse(principal.FindFirst(AltumClaims.Session)?.Value, out var sessionId) ||
                    !await ctx.HttpContext.RequestServices.GetRequiredService<SessionValidator>()
                        .IsValidAsync(userId, sessionId, ctx.HttpContext.RequestAborted))
                {
                    ctx.Fail("Sessão encerrada.");
                }
            },
        };
    });

builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<IAuthorizationHandler, PasswordChangedHandler>();
builder.Services.AddAuthorizationBuilder()
    // Todo endpoint exige autenticação e senha em dia, salvo indicação explícita.
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().AddRequirements(new PasswordChangedRequirement()).Build())
    .AddPolicy(AuthPolicies.AllowPasswordChangePending, p => p.RequireAuthenticatedUser());

builder.Services.AddAltumRateLimits();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
// Enums trafegam como texto (mesmo valor persistido no banco), estável a reordenações.
builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    // A API só é acessível pelo proxy (rede interna do Docker); confia no X-Forwarded-* recebido.
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

// ---------- Comandos de manutenção: --migrate e/ou --seed (encerram após executar) ----------
var migrate = args.Contains("--migrate");
var seed = args.Contains("--seed");
var autoMigrate = app.Configuration.GetValue("Database:AutoMigrate", false);
if (migrate || seed || autoMigrate)
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    if (migrate || autoMigrate)
    {
        logger.LogInformation("Aplicando migrations…");
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }
    if (seed || autoMigrate)
    {
        var seedOptions = scope.ServiceProvider.GetRequiredService<IOptions<SeedOptions>>().Value;
        await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync(seedOptions, app.Environment.IsDevelopment());
    }
    if (migrate || seed)
    {
        logger.LogInformation("Concluído.");
        return 0;
    }
}

// ---------- Pipeline ----------
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "same-origin";
    await next();
});

if (app.Configuration.GetValue("Api:EnableDocs", app.Environment.IsDevelopment()))
{
    app.MapOpenApi("/api/openapi/{documentName}.json").AllowAnonymous();
    app.UseSwaggerUI(o =>
    {
        o.RoutePrefix = "api/docs";
        o.SwaggerEndpoint("/api/openapi/v1.json", "Altum Morada API v1");
        // Envia o token CSRF (cookie am_csrf) nas requisições feitas pela interface do Swagger.
        o.UseRequestInterceptor("(req) => { const m = document.cookie.match(/(?:^|; )am_csrf=([^;]+)/); if (m) req.headers['X-CSRF-Token'] = decodeURIComponent(m[1]); return req; }");
    });
}

app.UseMiddleware<CsrfMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/api/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/api/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") }).AllowAnonymous();
app.MapControllers();

await app.RunAsync();
return 0;

public partial class Program;
