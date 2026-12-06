using AltumMorada.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Properties;

/// <summary>Listas de apoio para os formulários (catálogo de características, corretores ativos).</summary>
public sealed class LookupService(IAppDbContext db)
{
    public async Task<IReadOnlyList<FeatureRef>> FeaturesAsync(CancellationToken ct) =>
        await db.Features.AsNoTracking().Where(f => f.IsActive).OrderBy(f => f.Category).ThenBy(f => f.Name)
            .Select(f => new FeatureRef(f.Id, f.Name, f.Category)).ToListAsync(ct);

    public async Task<IReadOnlyList<BrokerItem>> BrokersAsync(CancellationToken ct) =>
        await BrokerQueries.ActiveBrokers(db).OrderBy(u => u.Name)
            .Select(u => new BrokerItem(u.Id, u.Name, u.Creci, u.CreciState)).ToListAsync(ct);
}
