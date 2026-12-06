using AltumMorada.Application.Abstractions;
using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Owners;
using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Security;

namespace AltumMorada.Application.Common;

/// <summary>
/// Escopo de dados por usuário (docs/business-rules.md §1). Quem tem <c>records.all</c> vê tudo; os demais
/// (corretores) veem apenas imóveis atribuídos, os proprietários desses imóveis e os clientes que cadastraram.
/// </summary>
public sealed class DataScope(ICurrentUser currentUser)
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

    public IQueryable<Client> Clients(IQueryable<Client> q) => All ? q : q.Where(c => c.CreatedById == UserId);

    /// <summary>Usuário com escopo restrito vê documento mascarado e nunca dados bancários.</summary>
    public bool SeesFullOwnerData => All;
    public bool SeesBankData => currentUser.HasPermission(Permissions.OwnersBankRead);
    public long CurrentUserId => UserId;
}
