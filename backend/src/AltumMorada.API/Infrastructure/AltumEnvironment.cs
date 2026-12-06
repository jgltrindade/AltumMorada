namespace AltumMorada.API.Infrastructure;

/// <summary>
/// Traduz as variáveis do arquivo .env / docker-compose (MYSQL_PASSWORD, JWT_SIGNING_KEY, …) para as chaves
/// de configuração da aplicação. Precedência: variável de ambiente real &gt; arquivo .env (somente em Development).
/// Assim existe uma única fonte de configuração para desenvolvimento e implantação.
/// </summary>
public static class AltumEnvironment
{
    private static readonly (string Env, string Key)[] Map =
    [
        ("JWT_SIGNING_KEY", "Auth:SigningKey"),
        ("JWT_ISSUER", "Auth:Issuer"),
        ("JWT_AUDIENCE", "Auth:Audience"),
        ("JWT_ACCESS_TOKEN_MINUTES", "Auth:AccessTokenMinutes"),
        ("REFRESH_TOKEN_DAYS", "Auth:RefreshTokenDays"),
        ("AUTH_SECURE_COOKIES", "Auth:SecureCookies"),
        ("SEED_ADMIN_NAME", "Seed:AdminName"),
        ("SEED_ADMIN_EMAIL", "Seed:AdminEmail"),
        ("SEED_ADMIN_PASSWORD", "Seed:AdminPassword"),
        ("SEED_DEMO_USERS", "Seed:DemoUsers"),
        ("SEED_DEMO_PASSWORD", "Seed:DemoPassword"),
        ("APP_PUBLIC_URL", "Seed:PublicBaseUrl"),
        ("STORAGE_ROOT", "Storage:Root"),
    ];

    public static void AddAltumEnvironment(this ConfigurationManager configuration, IHostEnvironment environment)
    {
        var dotEnv = environment.IsDevelopment() ? ReadDotEnv(environment.ContentRootPath) : new Dictionary<string, string>();
        string? Get(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v
            : dotEnv.TryGetValue(name, out var f) && f.Length > 0 ? f : null;

        var values = new Dictionary<string, string?>();
        foreach (var (env, key) in Map)
            if (Get(env) is { } value) values[key] = value;
        // STORAGE_ROOT do .env é o caminho dentro do contêiner (/data/storage); fora dele, usa Storage:Root do appsettings.
        if (Environment.GetEnvironmentVariable("STORAGE_ROOT") is not { Length: > 0 }) values.Remove("Storage:Root");

        if (string.IsNullOrEmpty(configuration.GetConnectionString("Default")) && Get("MYSQL_PASSWORD") is { } password)
        {
            var host = Get("MYSQL_HOST") ?? "127.0.0.1";
            var port = Get("MYSQL_PORT") ?? "3307";
            var database = Get("MYSQL_DATABASE") ?? "altum_morada";
            var user = Get("MYSQL_USER") ?? "altum_app";
            values["ConnectionStrings:Default"] = $"Server={host};Port={port};Database={database};User Id={user};Password={password};";
        }

        configuration.AddInMemoryCollection(values);
        // Variáveis no formato nativo (ex.: Auth__SigningKey) continuam tendo precedência.
        configuration.AddEnvironmentVariables();
    }

    private static Dictionary<string, string> ReadDotEnv(string contentRoot)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var dir = new DirectoryInfo(contentRoot);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, ".env"))) dir = dir.Parent;
        if (dir is null) return result;

        foreach (var raw in File.ReadAllLines(Path.Combine(dir.FullName, ".env")))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var idx = line.IndexOf('=');
            if (idx <= 0) continue;
            result[line[..idx].Trim()] = line[(idx + 1)..].Trim().Trim('"');
        }
        return result;
    }
}
