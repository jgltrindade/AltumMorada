using System.Text.Json;
using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Rentals;
using AltumMorada.Domain.Security;
using AltumMorada.Domain.Settings;
using AltumMorada.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AltumMorada.Infrastructure.Seeding;

/// <summary>
/// Seed idempotente: catálogo de permissões, perfis padrão, configurações iniciais, administrador inicial
/// e (somente em desenvolvimento) usuários de demonstração. Nunca remove dados existentes.
/// </summary>
public sealed class DatabaseSeeder(AppDbContext db, IPasswordHasher hasher, TimeProvider clock, ILogger<DatabaseSeeder> logger)
{
    public async Task SeedAsync(SeedOptions options, bool isDevelopment, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var newPermissionCodes = await SyncPermissionsAsync(ct);
        await SyncRolesAsync(newPermissionCodes, ct);
        await SeedSettingsAsync(options, now, ct);
        await SeedFeaturesAsync(ct);
        await SeedSequencesAsync(ct);
        await SeedAdjustmentIndexesAsync(ct);
        await db.SaveChangesAsync(ct);

        await SeedAdminAsync(options, now, ct);
        if (isDevelopment && options.DemoUsers) await SeedDemoUsersAsync(options, now, ct);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>Catálogo inicial de características de imóveis (somente as que ainda não existem).</summary>
    private async Task SeedFeaturesAsync(CancellationToken ct)
    {
        (string Name, FeatureCategory Category)[] catalog =
        [
            ("Piscina", FeatureCategory.Lazer), ("Churrasqueira", FeatureCategory.Lazer), ("Academia", FeatureCategory.Lazer),
            ("Salão de festas", FeatureCategory.Lazer), ("Playground", FeatureCategory.Lazer), ("Quadra esportiva", FeatureCategory.Lazer),
            ("Espaço gourmet", FeatureCategory.Lazer),
            ("Portaria 24h", FeatureCategory.Seguranca), ("Câmeras de segurança", FeatureCategory.Seguranca),
            ("Cerca elétrica", FeatureCategory.Seguranca), ("Condomínio fechado", FeatureCategory.Seguranca),
            ("Elevador", FeatureCategory.Infraestrutura), ("Gerador", FeatureCategory.Infraestrutura), ("Energia solar", FeatureCategory.Infraestrutura),
            ("Acessibilidade", FeatureCategory.Infraestrutura), ("Bicicletário", FeatureCategory.Infraestrutura),
            ("Ar-condicionado", FeatureCategory.Interno), ("Armários embutidos", FeatureCategory.Interno), ("Varanda", FeatureCategory.Interno),
            ("Varanda gourmet", FeatureCategory.Interno), ("Lavanderia", FeatureCategory.Interno), ("Escritório", FeatureCategory.Interno),
            ("Quintal", FeatureCategory.Interno), ("Closet", FeatureCategory.Interno), ("Lareira", FeatureCategory.Interno),
        ];
        var existing = (await db.Features.Select(f => f.Name).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, category) in catalog.Where(c => !existing.Contains(c.Name)))
            db.Features.Add(new Feature(name, category));
    }

    /// <summary>Índices de reajuste (somente cadastro; percentuais são informados manualmente com fonte — D10).</summary>
    private async Task SeedAdjustmentIndexesAsync(CancellationToken ct)
    {
        (string Code, string Name, string Description)[] catalog =
        [
            ("IPCA", "IPCA", "Índice Nacional de Preços ao Consumidor Amplo (IBGE)"),
            ("IGPM", "IGP-M", "Índice Geral de Preços do Mercado (FGV)"),
            ("INPC", "INPC", "Índice Nacional de Preços ao Consumidor (IBGE)"),
            ("IVAR", "IVAR", "Índice de Variação de Aluguéis Residenciais (FGV)"),
            ("FIXO", "Percentual fixo", "Percentual fixo pactuado em contrato"),
        ];
        var existing = (await db.AdjustmentIndexes.Select(i => i.Code).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, name, description) in catalog.Where(c => !existing.Contains(c.Code)))
            db.AdjustmentIndexes.Add(new AdjustmentIndex(code, name, description));
    }

    private async Task SeedSequencesAsync(CancellationToken ct)
    {
        var existing = await db.CodeSequences.Select(c => c.Name).ToListAsync(ct);
        foreach (var name in Sequences.All.Except(existing)) db.CodeSequences.Add(new CodeSequence(name));
        // Estado da roleta: linha única bloqueada (FOR UPDATE) em toda distribuição e confirmação de presença.
        if (!await db.LeadDistributionState.AnyAsync(ct))
            db.LeadDistributionState.Add(Domain.Commercial.LeadDistributionState.Initial(clock.GetUtcNow().UtcDateTime));
    }

    private async Task<HashSet<string>> SyncPermissionsAsync(CancellationToken ct)
    {
        var existing = await db.Permissions.ToDictionaryAsync(p => p.Code, ct);
        var created = new HashSet<string>();
        foreach (var def in Permissions.All)
        {
            if (existing.TryGetValue(def.Code, out var p)) p.Update(def.Module, def.Description);
            else
            {
                db.Permissions.Add(new Permission(def.Code, def.Module, def.Description));
                created.Add(def.Code);
            }
        }
        await db.SaveChangesAsync(ct);
        if (created.Count > 0) logger.LogInformation("Seed: {Count} permissões criadas", created.Count);
        return created;
    }

    /// <summary>
    /// Perfis novos recebem as permissões padrão. Perfis existentes só recebem permissões recém-criadas
    /// (novas versões do sistema), preservando ajustes feitos pelo administrador.
    /// </summary>
    private async Task SyncRolesAsync(HashSet<string> newPermissionCodes, CancellationToken ct)
    {
        var permissions = await db.Permissions.ToDictionaryAsync(p => p.Code, ct);
        var roles = await db.Roles.Include(r => r.Permissions).ToDictionaryAsync(r => r.Name, ct);

        foreach (var (roleName, defaults) in SystemRoles.DefaultPermissions)
        {
            if (!roles.TryGetValue(roleName, out var role))
            {
                role = new Role(roleName, SystemRoles.Descriptions[roleName], isSystem: true);
                db.Roles.Add(role);
                await db.SaveChangesAsync(ct);
                foreach (var code in defaults) role.AddPermission(permissions[code].Id);
                logger.LogInformation("Seed: perfil {Role} criado", roleName);
            }
            else
            {
                foreach (var code in defaults.Where(newPermissionCodes.Contains)) role.AddPermission(permissions[code].Id);
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedSettingsAsync(SeedOptions options, DateTime now, CancellationToken ct)
    {
        var defaults = new Dictionary<string, object>
        {
            ["presence"] = new { validityHours = 5, qrTtlMinutes = 5, publicBaseUrl = options.PublicBaseUrl },
            // Decisão D3 (docs/planning.md §9): padrões editáveis por contrato.
            ["rentals.defaults"] = new { lateFeePercent = 10.0m, interestPercentMonthly = 1.0m },
            ["uploads.limits"] = new { maxImageMb = 10, maxDocumentMb = 20, maxImagesPerProperty = 40 },
        };
        var keys = defaults.Keys.ToList();
        var existing = await db.SystemSettings.Where(s => keys.Contains(s.Key)).Select(s => s.Key).ToListAsync(ct);
        foreach (var (key, value) in defaults.Where(kv => !existing.Contains(kv.Key)))
            db.SystemSettings.Add(new SystemSetting(key, JsonSerializer.Serialize(value), now, null));
    }

    private async Task SeedAdminAsync(SeedOptions options, DateTime now, CancellationToken ct)
    {
        var adminRole = await db.Roles.SingleAsync(r => r.Name == SystemRoles.Administrator, ct);
        var hasAdmin = await db.UserRoles.AnyAsync(ur => ur.RoleId == adminRole.Id, ct);
        if (hasAdmin) return;

        if (string.IsNullOrWhiteSpace(options.AdminEmail) || string.IsNullOrWhiteSpace(options.AdminPassword))
        {
            logger.LogWarning("Seed: nenhum administrador existe e Seed:AdminEmail/AdminPassword não foram informados");
            return;
        }
        if (options.AdminPassword.Length < User.MinPasswordLength)
            throw new InvalidOperationException($"Seed:AdminPassword deve ter ao menos {User.MinPasswordLength} caracteres.");

        var admin = new User(options.AdminName, options.AdminEmail, hasher.Hash(options.AdminPassword), mustChangePassword: true, now);
        admin.SetRoles([adminRole.Id]);
        db.Users.Add(admin);
        logger.LogInformation("Seed: administrador inicial criado ({Email}); troca de senha exigida no primeiro acesso", admin.Email);
    }

    private async Task SeedDemoUsersAsync(SeedOptions options, DateTime now, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(options.DemoPassword) || options.DemoPassword.Length < User.MinPasswordLength)
        {
            logger.LogWarning("Seed: usuários de demonstração ignorados (Seed:DemoPassword ausente ou curta)");
            return;
        }

        var roles = await db.Roles.ToDictionaryAsync(r => r.Name, ct);
        (string Name, string Email, string Role, string? Creci)[] demo =
        [
            ("Administrador Demonstração", "administrador@altum.local", SystemRoles.Administrator, null),
            ("Gerente Demonstração", "gerente@altum.local", SystemRoles.Manager, null),
            ("Corretor Demonstração", "corretor@altum.local", SystemRoles.Broker, "123456"),
            ("Assistente Demonstração", "assistente@altum.local", SystemRoles.Assistant, null),
        ];

        foreach (var d in demo)
        {
            var normalized = User.NormalizeEmail(d.Email);
            if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalized, ct)) continue;
            var user = new User(d.Name, d.Email, hasher.Hash(options.DemoPassword), mustChangePassword: false, now);
            user.UpdateProfile(d.Name, d.Email, null, d.Creci, d.Creci is null ? null : "SP", d.Creci is null ? null : "Corretor de imóveis");
            user.SetRoles([roles[d.Role].Id]);
            db.Users.Add(user);
        }
        logger.LogInformation("Seed: usuários de demonstração verificados");
    }
}
