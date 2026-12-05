namespace AltumMorada.Infrastructure.Seeding;

public sealed class SeedOptions
{
    public const string Section = "Seed";

    public string AdminName { get; set; } = "Administrador";
    public string? AdminEmail { get; set; }
    public string? AdminPassword { get; set; }

    /// <summary>Cria um usuário por perfil para demonstração. Ignorado fora do ambiente Development.</summary>
    public bool DemoUsers { get; set; }
    public string? DemoPassword { get; set; }

    /// <summary>URL pública usada no QR Code de presença (ex.: https://altum.local).</summary>
    public string PublicBaseUrl { get; set; } = "https://altum.local";
}
