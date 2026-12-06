using AltumMorada.Application.Abstractions;
using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Owners;
using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Rentals;
using AltumMorada.Domain.Security;

namespace AltumMorada.Application.Common;

/// <summary>
/// Escopo de dados por usuário (docs/business-rules.md §1). Quem tem <c>records.all</c> vê tudo; os demais
/// (corretores) veem apenas imóveis atribuídos, os proprietários desses imóveis, os próprios leads, negociações e visitas
/// e os clientes que cadastraram ou que estão ligados a esses leads, negociações e visitas.
/// </summary>
public sealed class DataScope(ICurrentUser currentUser, IAppDbContext db)
{
    public bool All => currentUser.HasPermission(Permissions.RecordsAll);

    private long UserId => currentUser.UserId ?? 0;

    public IQueryable<Property> Properties(IQueryable<Property> q) =>
        All ? q : q.Where(p => p.Brokers.Any(b => b.BrokerId == UserId && b.EndDate == null)
                               || p.Offers.Any(o => o.ResponsibleBrokerId == UserId
                                                    && (o.Status == OfferStatus.Rascunho || o.Status == OfferStatus.Disponivel
                                                        || o.Status == OfferStatus.Reservada || o.Status == OfferStatus.Suspensa)));

    public IQueryable<Owner> Owners(IQueryable<Owner> q, IQueryable<Property> properties)
    {
        if (All) return q;
        var scoped = Properties(properties); // fora da lambda: chamada de método não é traduzível dentro da expressão
        return q.Where(o => scoped.Any(p => p.Owners.Any(po => po.OwnerId == o.Id && po.EndDate == null)));
    }

    public IQueryable<Client> Clients(IQueryable<Client> q)
    {
        if (All) return q;
        var me = UserId;
        var leads = db.Leads;
        var negotiations = db.Negotiations;
        var visits = db.PropertyVisits;
        return q.Where(c => c.CreatedById == me
                            || leads.Any(l => l.ClientId == c.Id && l.AssignedBrokerId == me)
                            || negotiations.Any(n => n.ClientId == c.Id && n.BrokerId == me)
                            || visits.Any(v => v.ClientId == c.Id && v.BrokerId == me));
    }

    public IQueryable<Lead> Leads(IQueryable<Lead> q) => All ? q : q.Where(l => l.AssignedBrokerId == UserId);

    public IQueryable<Negotiation> Negotiations(IQueryable<Negotiation> q) => All ? q : q.Where(n => n.BrokerId == UserId);

    public IQueryable<PropertyVisit> Visits(IQueryable<PropertyVisit> q) => All ? q : q.Where(v => v.BrokerId == UserId);

    /// <summary>Contratos de locação: sem <c>records.all</c>, apenas aqueles em que o usuário é o corretor responsável.</summary>
    public IQueryable<RentalContract> Contracts(IQueryable<RentalContract> q) => All ? q : q.Where(c => c.BrokerId == UserId);

    /// <summary>Manutenções: sem <c>records.all</c>, as dos contratos do corretor ou dos imóveis atribuídos a ele.</summary>
    public IQueryable<MaintenanceRequest> Maintenance(IQueryable<MaintenanceRequest> q)
    {
        if (All) return q;
        var me = UserId;
        var contracts = db.RentalContracts;
        var properties = Properties(db.Properties);
        return q.Where(m => (m.ContractId != null && contracts.Any(c => c.Id == m.ContractId && c.BrokerId == me))
                            || properties.Any(p => p.Id == m.PropertyId));
    }

    /// <summary>Usuário com escopo restrito vê documento mascarado e nunca dados bancários.</summary>
    public bool SeesFullOwnerData => All;
    public bool SeesBankData => currentUser.HasPermission(Permissions.OwnersBankRead);
    public bool Has(string permission) => currentUser.HasPermission(permission);
    public long CurrentUserId => UserId;
    public long? UserIdOrNull => currentUser.UserId;
}
