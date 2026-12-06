using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Commercial;
using AltumMorada.Application.Common;
using AltumMorada.Application.Properties;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Properties;
using AltumMorada.Domain.Rentals;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using static AltumMorada.Application.Commercial.CommercialGuards;

namespace AltumMorada.Application.Rentals;

/// <summary>
/// Contratos de locação (docs/business-rules.md §6.1). Mudanças de situação que ocupam o imóvel rodam com o imóvel e o
/// contrato bloqueados (FOR UPDATE) e verificam sobreposição de vigência. A ativação marca a oferta como Alugada e converte
/// a negociação de origem.
/// </summary>
public sealed class ContractService(
    IAppDbContext db,
    IAuditLogger audit,
    DataScope scope,
    CodeGenerator codes,
    TimeProvider clock,
    NegotiationService negotiations,
    IValidator<ContractRequest> validator,
    IValidator<GuaranteeRequest> guaranteeValidator,
    IValidator<ContractTerminateRequest> terminateValidator)
{
    private static readonly OfferStatus[] ContractableOffers = [OfferStatus.Disponivel, OfferStatus.Reservada];
    private static readonly NegotiationStatus[] OpenNegotiation = [NegotiationStatus.Aberta, NegotiationStatus.EmAndamento, NegotiationStatus.Proposta];

    public async Task<IReadOnlyList<AdjustmentIndexDto>> IndexesAsync(CancellationToken ct) =>
        await db.AdjustmentIndexes.AsNoTracking().Where(i => i.IsActive).OrderBy(i => i.Id)
            .Select(i => new AdjustmentIndexDto(i.Id, i.Code, i.Name, i.Description)).ToListAsync(ct);

    public async Task<PagedResult<ContractListItem>> ListAsync(ContractListQuery query, CancellationToken ct)
    {
        var q = scope.Contracts(db.RentalContracts.AsNoTracking());
        var properties = db.Properties.IgnoreQueryFilters();
        var parties = db.RentalContractParties;
        var clients = db.Clients.IgnoreQueryFilters();
        var owners = db.Owners.IgnoreQueryFilters();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(c => c.Code.Contains(s)
                             || properties.Any(p => p.Id == c.PropertyId && (p.Code.Contains(s) || p.Title.Contains(s)))
                             || parties.Any(pa => pa.ContractId == c.Id && pa.EndDate == null
                                                  && (clients.Any(cl => cl.Id == pa.ClientId && cl.Name.Contains(s))
                                                      || owners.Any(o => o.Id == pa.OwnerId && o.Name.Contains(s)))));
        }
        if (query.Status is { } status) q = q.Where(c => c.Status == status);
        if (query.PropertyId is { } propertyId) q = q.Where(c => c.PropertyId == propertyId);
        if (query.BrokerId is { } brokerId) q = q.Where(c => c.BrokerId == brokerId);
        if (query.ClientId is { } clientId) q = q.Where(c => parties.Any(pa => pa.ContractId == c.Id && pa.ClientId == clientId && pa.EndDate == null));
        if (query.OwnerId is { } ownerId) q = q.Where(c => parties.Any(pa => pa.ContractId == c.Id && pa.OwnerId == ownerId && pa.EndDate == null));

        var page = new PageRequest(query.Page, query.PageSize);
        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(c => c.Id)
            .Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(c => new
            {
                c.Id, c.Code, c.Status, c.PropertyId, c.StartDate, c.EndDate, c.TerminatedAt, c.CurrentRent, c.DueDay, c.NextAdjustmentDate,
                c.BrokerId, c.Version,
                Property = properties.Where(p => p.Id == c.PropertyId).Select(p => new { p.Code, p.Title }).FirstOrDefault(),
            })
            .ToListAsync(ct);
        var ids = rows.Select(r => r.Id).ToList();
        var tenants = await RentalText.TenantNamesAsync(db, ids, ct);
        var landlords = await LandlordNamesAsync(ids, ct);
        var users = await RentalText.UserNamesAsync(db, rows.Select(r => (long?)r.BrokerId), ct);
        var items = rows.Select(r => new ContractListItem(r.Id, r.Code, r.Status, r.PropertyId, r.Property?.Code ?? "—", r.Property?.Title ?? "—",
            tenants.GetValueOrDefault(r.Id), landlords.GetValueOrDefault(r.Id), r.StartDate, r.EndDate, r.TerminatedAt, r.CurrentRent, r.DueDay,
            r.NextAdjustmentDate, r.BrokerId, users.GetValueOrDefault(r.BrokerId, "—"), r.Version)).ToList();
        return new PagedResult<ContractListItem>(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<ContractDetail> GetAsync(long id, CancellationToken ct)
    {
        var c = await scope.Contracts(db.RentalContracts.AsNoTracking())
                    .Include(x => x.Parties).Include(x => x.Guarantees).AsSplitQuery()
                    .SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Contrato", id);
        return await ToDetailAsync(c, ct);
    }

    /// <summary>Ofertas de locação disponíveis/reservadas para novo contrato.</summary>
    public async Task<IReadOnlyList<ContractOfferOption>> OfferOptionsAsync(string? search, CancellationToken ct)
    {
        var properties = db.Properties;
        var q = db.PropertyOffers.AsNoTracking()
            .Where(o => o.Purpose == OfferPurpose.Locacao && ContractableOffers.Contains(o.Status) && properties.Any(p => p.Id == o.PropertyId));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(o => properties.Any(p => p.Id == o.PropertyId && (p.Code.Contains(s) || p.Title.Contains(s)
                                                                       || (p.Address.District != null && p.Address.District.Contains(s)))));
        }
        return await q.OrderByDescending(o => o.Id).Take(30)
            .Select(o => new ContractOfferOption(o.Id, o.PropertyId,
                properties.Where(p => p.Id == o.PropertyId).Select(p => p.Code).First(),
                properties.Where(p => p.Id == o.PropertyId).Select(p => p.Title).First(),
                properties.Where(p => p.Id == o.PropertyId).Select(p => p.Address.District).First(),
                properties.Where(p => p.Id == o.PropertyId).Select(p => p.Address.City).First(),
                o.Price, o.Status))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Sugestão de preenchimento: imóvel/oferta/corretor da negociação (ou da oferta), aluguel da proposta aceita (ou preço
    /// da oferta), locadores = proprietários atuais do imóvel e locatário = cliente da negociação.
    /// </summary>
    public async Task<ContractPrefill> PrefillAsync(long? negotiationId, long? offerId, CancellationToken ct)
    {
        var warnings = new List<string>();
        long? brokerId = null;
        long? clientId = null;
        decimal? suggestedRent = null;
        string? negotiationCode = null;
        if (negotiationId is { } nid)
        {
            var n = await scope.Negotiations(db.Negotiations.AsNoTracking()).Include(x => x.Proposals).SingleOrDefaultAsync(x => x.Id == nid, ct)
                    ?? throw new NotFoundException("Negociação", nid);
            if (n.Type != NegotiationType.Locacao) throw Invalid("NegotiationId", "A negociação não é de locação.");
            if (!OpenNegotiation.Contains(n.Status)) throw Invalid("NegotiationId", "A negociação não está em aberto.");
            offerId = n.OfferId;
            brokerId = n.BrokerId;
            clientId = n.ClientId;
            negotiationCode = n.Code;
            suggestedRent = n.Proposals.Where(p => p.Status == ProposalStatus.Aceita).Select(p => (decimal?)p.Amount).FirstOrDefault();
            if (suggestedRent is null) warnings.Add("A negociação ainda não tem proposta aceita: a ativação do contrato exigirá uma.");
        }
        if (offerId is not { } oid) throw Invalid("OfferId", "Informe a negociação ou a oferta de locação.");

        var offer = await db.PropertyOffers.AsNoTracking().SingleOrDefaultAsync(o => o.Id == oid, ct) ?? throw Invalid("OfferId", "Oferta não encontrada.");
        if (offer.Purpose != OfferPurpose.Locacao) throw Invalid("OfferId", "A oferta não é de locação.");
        var property = await db.Properties.AsNoTracking().Where(p => p.Id == offer.PropertyId).Select(p => new { p.Id, p.Code, p.Title })
                           .SingleOrDefaultAsync(ct) ?? throw Invalid("OfferId", "Imóvel não encontrado.");
        brokerId ??= offer.ResponsibleBrokerId;
        suggestedRent ??= offer.Price;
        if (!ContractableOffers.Contains(offer.Status)) warnings.Add("A oferta não está disponível nem reservada: ela não será marcada como alugada.");

        var today = clock.Today();
        var parties = new List<ContractPartyDto>();
        var currentOwners = await db.PropertyOwners.AsNoTracking().Where(po => po.PropertyId == property.Id && po.EndDate == null)
            .OrderBy(po => po.Id).Select(po => new { po.OwnerId, po.SharePercent }).ToListAsync(ct);
        var ownerIds = currentOwners.Select(o => o.OwnerId).ToList();
        var ownerData = await db.Owners.AsNoTracking().Where(o => ownerIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => new { o.Name, o.Document }, ct);
        var shares = SuggestShares(currentOwners.Select(o => o.SharePercent).ToList(), out var guessed);
        if (currentOwners.Count == 0) warnings.Add("O imóvel não tem proprietários vigentes: cadastre-os antes de definir os locadores.");
        else if (guessed) warnings.Add("Participações dos proprietários sugeridas em partes iguais: confira antes de salvar.");
        for (var i = 0; i < currentOwners.Count; i++)
        {
            var o = currentOwners[i];
            var data = ownerData.GetValueOrDefault(o.OwnerId);
            parties.Add(new ContractPartyDto(0, ContractPartyRole.Locador, null, o.OwnerId, data?.Name ?? "—", RentalText.Document(data?.Document),
                shares[i], i == 0, today, null));
        }
        if (clientId is { } cid)
        {
            var client = await db.Clients.AsNoTracking().Where(c => c.Id == cid).Select(c => new { c.Name, c.Document }).SingleOrDefaultAsync(ct);
            if (client is not null)
                parties.Add(new ContractPartyDto(0, ContractPartyRole.Locatario, cid, null, client.Name, client.Document is null ? null : RentalText.Document(client.Document),
                    null, true, today, null));
        }

        var brokerName = brokerId is { } b ? await db.Users.AsNoTracking().Where(u => u.Id == b).Select(u => u.Name).SingleOrDefaultAsync(ct) : null;
        var defaults = await RentalDefaults.LoadAsync(db, ct);
        return new ContractPrefill(property.Id, property.Code, property.Title, offer.Id, offer.Price, negotiationId, negotiationCode, brokerId, brokerName,
            suggestedRent, defaults.LateFeePercent, defaults.InterestPercentMonthly, parties, warnings);
    }

    /// <summary>Participações informadas e somando 100 são usadas; caso contrário, partes iguais (4 casas, diferença no primeiro).</summary>
    internal static decimal[] SuggestShares(IReadOnlyList<decimal?> shares, out bool guessed)
    {
        guessed = false;
        if (shares.Count == 0) return [];
        if (shares.All(s => s is > 0) && shares.Sum(s => s!.Value) == RentalContract.FullShare) return shares.Select(s => s!.Value).ToArray();
        guessed = shares.Count > 1;
        var each = decimal.Round(RentalContract.FullShare / shares.Count, 4, MidpointRounding.ToZero);
        var result = Enumerable.Repeat(each, shares.Count).ToArray();
        result[0] += RentalContract.FullShare - each * shares.Count;
        return result;
    }

    public async Task<ContractDetail> CreateAsync(ContractRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var (propertyId, offerId, negotiationId, negotiationBroker) = await ResolveOriginAsync(request.PropertyId, request.OfferId, request.NegotiationId, null, ct);
        var brokerId = await ResolveBrokerAsync(request.BrokerId ?? negotiationBroker, ct);
        var terms = await ToTermsAsync(request, ct);
        var parties = await ValidatePartiesAsync(propertyId, request.Parties ?? [], ct);

        var today = clock.Today();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var number = await codes.NextNumberAsync(Sequences.Contract, ct);
        var code = $"CT-{today.Year}-{number:D4}";
        var contract = new RentalContract(code, propertyId, offerId, negotiationId, brokerId, terms);
        contract.SetParties(parties, today);
        db.RentalContracts.Add(contract);
        await db.SaveChangesAsync(ct);
        audit.Log(AuditActions.Create, nameof(RentalContract), contract.Id.ToString(), $"Contrato {code} cadastrado",
            new { contract.PropertyId, contract.OfferId, contract.NegotiationId, contract.StartDate, contract.EndDate, contract.InitialRent, contract.DueDay });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(contract.Id, ct);
    }

    /// <summary>Alteração das condições e das partes (somente em elaboração).</summary>
    public async Task<ContractDetail> UpdateAsync(long id, ContractRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var c = await LockAndLoadAsync(id, ct);
        EnsureVersion(c.Version, request.Version, "O contrato");
        if (request.PropertyId != c.PropertyId || request.OfferId != c.OfferId || request.NegotiationId != c.NegotiationId)
            throw new BusinessRuleException("contracts.origin_immutable", "Imóvel, oferta e negociação não podem ser alterados: exclua o rascunho e cadastre outro.");
        var brokerId = request.BrokerId is { } b && b != c.BrokerId ? await ResolveBrokerAsync(b, ct) : c.BrokerId;
        var terms = await ToTermsAsync(request, ct);
        var before = Snapshot(c);
        c.UpdateTerms(brokerId, terms);
        if (request.Parties is not null) c.SetParties(await ValidatePartiesAsync(c.PropertyId, request.Parties, ct), clock.Today());
        audit.Log(AuditActions.Update, nameof(RentalContract), c.Id.ToString(), $"Contrato {c.Code} alterado", new { before, after = Snapshot(c) });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Partes vigentes. Após a elaboração, alterações encerram a parte antiga e criam nova (histórico).</summary>
    public async Task<ContractDetail> SetPartiesAsync(long id, ContractPartiesRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var c = await LockAndLoadAsync(id, ct);
        EnsureVersion(c.Version, request.Version, "O contrato");
        var parties = await ValidatePartiesAsync(c.PropertyId, request.Parties, ct);
        var before = c.CurrentParties.Select(p => new { p.Role, p.ClientId, p.OwnerId, p.SharePercent }).ToList();
        c.SetParties(parties, clock.Today());
        audit.Log(RentalAuditActions.PartiesChanged, nameof(RentalContract), c.Id.ToString(), $"Partes do contrato {c.Code} alteradas",
            new { before, after = c.CurrentParties.Select(p => new { p.Role, p.ClientId, p.OwnerId, p.SharePercent }) });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ContractDetail> AddGuaranteeAsync(long id, GuaranteeRequest request, CancellationToken ct)
    {
        await guaranteeValidator.ValidateAndThrowAsync(request, ct);
        if (request.GuarantorClientId is { } g && !await db.Clients.AnyAsync(x => x.Id == g, ct))
            throw Invalid("GuarantorClientId", "Fiador não encontrado.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var c = await LockAndLoadAsync(id, ct);
        EnsureVersion(c.Version, request.Version, "O contrato");
        var guarantee = c.AddGuarantee(request.Type, request.Amount, request.GuarantorClientId, request.Insurer, request.PolicyNumber,
            request.ValidFrom, request.ValidTo, request.Notes);
        await db.SaveChangesAsync(ct);
        audit.Log(RentalAuditActions.GuaranteeAdded, nameof(RentalGuarantee), guarantee.Id.ToString(), $"Garantia ({guarantee.Type}) registrada no contrato {c.Code}",
            new { contract = c.Id, guarantee.Type, guarantee.Amount, guarantee.ValidFrom, guarantee.ValidTo });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ContractDetail> ChangeGuaranteeStatusAsync(long id, long guaranteeId, GuaranteeStatusRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var c = await LockAndLoadAsync(id, ct);
        EnsureVersion(c.Version, request.Version, "O contrato");
        c.ChangeGuaranteeStatus(guaranteeId, request.Status); // alteração em filha também incrementa a versão do contrato (interceptor)
        audit.Log(RentalAuditActions.GuaranteeStatusChanged, nameof(RentalGuarantee), guaranteeId.ToString(),
            $"Garantia do contrato {c.Code} → {request.Status}", new { contract = c.Id, request.Status });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public Task<ContractDetail> SendForSignatureAsync(long id, ContractVersionRequest request, CancellationToken ct) =>
        TransitionAsync(id, request.Version, lockProperty: true, (c, _) => c.SendForSignature(), ct);

    public Task<ContractDetail> BackToDraftAsync(long id, ContractVersionRequest request, CancellationToken ct) =>
        TransitionAsync(id, request.Version, lockProperty: false, (c, _) => c.BackToDraft(), ct);

    public Task<ContractDetail> SuspendAsync(long id, ContractVersionRequest request, CancellationToken ct) =>
        TransitionAsync(id, request.Version, lockProperty: false, (c, _) => c.Suspend(), ct);

    public Task<ContractDetail> ResumeAsync(long id, ContractVersionRequest request, CancellationToken ct) =>
        TransitionAsync(id, request.Version, lockProperty: false, (c, _) => c.Resume(), ct);

    /// <summary>
    /// Ativação (assinatura registrada): sem sobreposição no imóvel; oferta → Alugada (quando disponível/reservada);
    /// negociação de origem → Ganha; lead → Ganho; demais negociações da oferta → Perdida.
    /// </summary>
    public async Task<ContractDetail> ActivateAsync(long id, ContractActivateRequest request, CancellationToken ct)
    {
        var today = clock.Today();
        if (request.SignedAt > today) throw Invalid("SignedAt", "A data de assinatura não pode ser futura.");
        var propertyId = await PropertyOfAsync(id, ct);
        var now = clock.UtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await RentalLocks.Property(db, propertyId, ct);
        var c = await LockAndLoadAsync(id, ct);
        EnsureVersion(c.Version, request.Version, "O contrato");
        await EnsureNoOverlapAsync(c, ct);
        c.Activate(request.SignedAt, now);

        var closedOffers = new List<long>();
        if (c.OfferId is { } offerId)
        {
            var property = await db.Properties.Include(p => p.Offers).SingleAsync(p => p.Id == c.PropertyId, ct);
            var offer = property.Offers.Single(o => o.Id == offerId);
            if (PropertyOffer.CanTransition(offer.Status, OfferStatus.Alugada))
            {
                closedOffers.AddRange(property.ChangeOfferStatus(offerId, OfferStatus.Alugada, today, now).Select(o => o.Id));
                closedOffers.Add(offerId);
            }
        }
        await negotiations.CloseForRentalAsync(c.NegotiationId, closedOffers, c.Code, ct);
        audit.Log(RentalAuditActions.ContractActivated, nameof(RentalContract), c.Id.ToString(), $"Contrato {c.Code} ativado (assinado em {c.SignedAt:dd/MM/yyyy})",
            new { c.SignedAt, offerClosed = closedOffers.Count > 0, c.NegotiationId });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// Encerramento/rescisão: cobranças não pagas de competências posteriores à data são canceladas (as com pagamento ficam
    /// para tratamento manual) e reajustes pendentes são cancelados.
    /// </summary>
    public async Task<ContractDetail> TerminateAsync(long id, ContractTerminateRequest request, CancellationToken ct)
    {
        await terminateValidator.ValidateAndThrowAsync(request, ct);
        var today = clock.Today();
        if (request.Date > today) throw Invalid("Date", "A data de encerramento não pode ser futura.");
        var now = clock.UtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var c = await LockAndLoadAsync(id, ct);
        EnsureVersion(c.Version, request.Version, "O contrato");
        c.Terminate(request.Kind, request.Date, request.Reason);

        var reason = $"Contrato {(request.Kind == ContractStatus.Rescindido ? "rescindido" : "encerrado")} em {request.Date:dd/MM/yyyy}.";
        var future = await db.RentalCharges.Where(x => x.ContractId == id && x.Status != ChargeStatus.Cancelada && x.Competence > request.Date).ToListAsync(ct);
        var cancelled = new List<long>();
        foreach (var charge in future.Where(x => x.PaidAmount == 0))
        {
            charge.Cancel(reason, now, scope.UserIdOrNull);
            cancelled.Add(charge.Id);
        }
        var pending = await db.RentalAdjustments.Where(a => a.ContractId == id
                                                            && (a.Status == AdjustmentStatus.Proposto || a.Status == AdjustmentStatus.Aprovado)).ToListAsync(ct);
        foreach (var a in pending) a.Cancel(scope.CurrentUserId, reason);

        audit.Log(RentalAuditActions.ContractTerminated, nameof(RentalContract), c.Id.ToString(), $"Contrato {c.Code}: {c.Status} em {request.Date:dd/MM/yyyy}",
            new { c.Status, c.TerminatedAt, c.TerminationReason, cancelledCharges = cancelled, keptWithPayments = future.Count - cancelled.Count,
                cancelledAdjustments = pending.Select(a => a.Id) });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Exclusão física apenas em elaboração (sem registros financeiros).</summary>
    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var c = await LockAndLoadAsync(id, ct);
        if (c.Status != ContractStatus.EmElaboracao)
            throw new BusinessRuleException("contracts.not_deletable", "Somente contratos em elaboração podem ser excluídos.");
        if (await db.RentalOccurrences.AnyAsync(o => o.ContractId == id, ct) || await db.MaintenanceRequests.AnyAsync(m => m.ContractId == id, ct))
            throw new BusinessRuleException("contracts.has_records", "O contrato tem ocorrências ou manutenções vinculadas.");
        db.RentalContracts.Remove(c);
        audit.Log(AuditActions.Delete, nameof(RentalContract), c.Id.ToString(), $"Rascunho de contrato {c.Code} excluído", null);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    // ---------------- auxiliares ----------------

    private async Task<ContractDetail> TransitionAsync(long id, int? version, bool lockProperty, Action<RentalContract, DateTime> change, CancellationToken ct)
    {
        var propertyId = lockProperty ? await PropertyOfAsync(id, ct) : 0;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (lockProperty) await RentalLocks.Property(db, propertyId, ct);
        var c = await LockAndLoadAsync(id, ct);
        EnsureVersion(c.Version, version, "O contrato");
        var from = c.Status;
        change(c, clock.UtcNow());
        if (RentalText.Occupying.Contains(c.Status)) await EnsureNoOverlapAsync(c, ct);
        audit.Log(AuditActions.StatusChanged, nameof(RentalContract), c.Id.ToString(), $"Contrato {c.Code}: {from} → {c.Status}", new { from, to = c.Status });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    private async Task<long> PropertyOfAsync(long id, CancellationToken ct) =>
        await scope.Contracts(db.RentalContracts.AsNoTracking()).Where(c => c.Id == id).Select(c => (long?)c.PropertyId).SingleOrDefaultAsync(ct)
        ?? throw new NotFoundException("Contrato", id);

    /// <summary>Bloqueia o contrato (FOR UPDATE) e o carrega com partes e garantias. Exige transação.</summary>
    private async Task<RentalContract> LockAndLoadAsync(long id, CancellationToken ct)
    {
        if (!await RentalLocks.Contract(db, id, ct)) throw new NotFoundException("Contrato", id);
        return await scope.Contracts(db.RentalContracts).Include(x => x.Parties).Include(x => x.Guarantees).AsSplitQuery()
                   .SingleOrDefaultAsync(x => x.Id == id, ct)
               ?? throw new NotFoundException("Contrato", id);
    }

    /// <summary>Sem dois contratos que ocupam o imóvel (aguardando assinatura, ativo, suspenso) com vigências sobrepostas.</summary>
    private async Task EnsureNoOverlapAsync(RentalContract c, CancellationToken ct)
    {
        var others = await db.RentalContracts.AsNoTracking()
            .Where(x => x.PropertyId == c.PropertyId && x.Id != c.Id && RentalText.Occupying.Contains(x.Status))
            .Select(x => new { x.Code, x.StartDate, x.EndDate, x.TerminatedAt }).ToListAsync(ct);
        var clash = others.FirstOrDefault(o => o.StartDate <= c.EndDate && (o.TerminatedAt is { } t && t < o.EndDate ? t : o.EndDate) >= c.StartDate);
        if (clash is not null)
            throw new BusinessRuleException("contracts.overlap",
                $"O imóvel já tem o contrato {clash.Code} vigente de {clash.StartDate:dd/MM/yyyy} a {clash.EndDate:dd/MM/yyyy}, que se sobrepõe a este período.");
    }

    private async Task<(long PropertyId, long? OfferId, long? NegotiationId, long? NegotiationBroker)> ResolveOriginAsync(long propertyId, long? offerId,
        long? negotiationId, long? contractId, CancellationToken ct)
    {
        long? negotiationBroker = null;
        if (negotiationId is { } nid)
        {
            var n = await scope.Negotiations(db.Negotiations.AsNoTracking()).SingleOrDefaultAsync(x => x.Id == nid, ct)
                    ?? throw Invalid("NegotiationId", "Negociação não encontrada.");
            if (n.Type != NegotiationType.Locacao) throw Invalid("NegotiationId", "A negociação não é de locação.");
            if (!OpenNegotiation.Contains(n.Status)) throw Invalid("NegotiationId", "A negociação não está em aberto.");
            if (n.PropertyId != propertyId) throw Invalid("NegotiationId", "A negociação é de outro imóvel.");
            if (offerId is { } o && o != n.OfferId) throw Invalid("OfferId", "A oferta é diferente da oferta da negociação.");
            offerId = n.OfferId;
            negotiationBroker = n.BrokerId;
            if (await db.RentalContracts.AnyAsync(c => c.NegotiationId == nid && c.Id != (contractId ?? 0)
                                                       && c.Status != ContractStatus.Encerrado && c.Status != ContractStatus.Rescindido, ct))
                throw new BusinessRuleException("contracts.negotiation_in_use", "Já existe contrato para esta negociação.");
        }
        if (!await db.Properties.AnyAsync(p => p.Id == propertyId, ct)) throw Invalid("PropertyId", "Imóvel não encontrado.");
        if (offerId is { } oid)
        {
            var offer = await db.PropertyOffers.AsNoTracking().Where(o => o.Id == oid).Select(o => new { o.PropertyId, o.Purpose }).SingleOrDefaultAsync(ct)
                        ?? throw Invalid("OfferId", "Oferta não encontrada.");
            if (offer.PropertyId != propertyId) throw Invalid("OfferId", "A oferta é de outro imóvel.");
            if (offer.Purpose != OfferPurpose.Locacao) throw Invalid("OfferId", "A oferta não é de locação.");
        }
        return (propertyId, offerId, negotiationId, negotiationBroker);
    }

    private async Task<long> ResolveBrokerAsync(long? requested, CancellationToken ct)
    {
        var brokerId = requested ?? scope.CurrentUserId;
        if (!await db.Users.AnyAsync(u => u.Id == brokerId && u.IsActive, ct))
            throw Invalid("BrokerId", "Corretor responsável não encontrado ou inativo.");
        return brokerId;
    }

    private async Task<ContractTerms> ToTermsAsync(ContractRequest r, CancellationToken ct)
    {
        if (!await db.AdjustmentIndexes.AnyAsync(i => i.Id == r.AdjustmentIndexId && i.IsActive, ct))
            throw Invalid("AdjustmentIndexId", "Índice de reajuste não encontrado.");
        var defaults = r.LateFeePercent is null || r.InterestPercentMonthly is null ? await RentalDefaults.LoadAsync(db, ct) : null;
        return new ContractTerms(r.StartDate, r.EndDate, r.InitialRent, r.DueDay, r.AdjustmentIndexId, r.AdjustmentPeriodMonths,
            r.LateFeePercent ?? defaults!.LateFeePercent, r.InterestPercentMonthly ?? defaults!.InterestPercentMonthly, r.AdminFeePercent, r.ProRata,
            r.TenantPaysCondo, r.TenantPaysIptu, r.CondoAmount, r.IptuMonthlyAmount, r.Notes);
    }

    /// <summary>Clientes/proprietários existentes; locadores precisam ser proprietários vigentes do imóvel.</summary>
    private async Task<List<ContractPartyInput>> ValidatePartiesAsync(long propertyId, IReadOnlyList<ContractPartyRequest> parties, CancellationToken ct)
    {
        var clientIds = parties.Where(p => p.ClientId is not null).Select(p => p.ClientId!.Value).Distinct().ToList();
        if (clientIds.Count > 0 && await db.Clients.CountAsync(c => clientIds.Contains(c.Id), ct) != clientIds.Count)
            throw Invalid("Parties", "Cliente informado nas partes não encontrado.");
        var ownerIds = parties.Where(p => p.OwnerId is not null).Select(p => p.OwnerId!.Value).Distinct().ToList();
        if (ownerIds.Count > 0)
        {
            var current = await db.PropertyOwners.AsNoTracking().Where(po => po.PropertyId == propertyId && po.EndDate == null)
                .Select(po => po.OwnerId).ToListAsync(ct);
            if (ownerIds.Except(current).Any()) throw Invalid("Parties", "Locador deve ser proprietário vigente do imóvel.");
        }
        return parties.Select(p => new ContractPartyInput(p.Role, p.ClientId, p.OwnerId, p.SharePercent, p.IsPrimary)).ToList();
    }

    private static object Snapshot(RentalContract c) => new
    {
        c.BrokerId, c.StartDate, c.EndDate, c.InitialRent, c.DueDay, c.AdjustmentIndexId, c.AdjustmentPeriodMonths, c.LateFeePercent,
        c.InterestPercentMonthly, c.AdminFeePercent, c.ProRata, c.TenantPaysCondo, c.TenantPaysIptu, c.CondoAmount, c.IptuMonthlyAmount,
    };

    private async Task<Dictionary<long, string>> LandlordNamesAsync(IReadOnlyCollection<long> contractIds, CancellationToken ct)
    {
        if (contractIds.Count == 0) return [];
        var owners = db.Owners.IgnoreQueryFilters();
        var rows = await db.RentalContractParties.AsNoTracking()
            .Where(p => contractIds.Contains(p.ContractId) && p.Role == ContractPartyRole.Locador && p.EndDate == null)
            .Select(p => new { p.ContractId, p.IsPrimary, p.Id, Name = owners.Where(o => o.Id == p.OwnerId).Select(o => o.Name).FirstOrDefault() })
            .ToListAsync(ct);
        return rows.GroupBy(r => r.ContractId).ToDictionary(g => g.Key, g =>
        {
            var first = g.OrderByDescending(r => r.IsPrimary).ThenBy(r => r.Id).First().Name ?? "—";
            return g.Count() > 1 ? $"{first} e mais {g.Count() - 1}" : first;
        });
    }

    private async Task<ContractDetail> ToDetailAsync(RentalContract c, CancellationToken ct)
    {
        var today = clock.Today();
        var property = await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => p.Id == c.PropertyId)
            .Select(p => new { p.Code, p.Title, p.Address.Street, p.Address.Number, p.Address.District, p.Address.City, p.Address.State }).SingleAsync(ct);
        var offerStatus = c.OfferId is { } oid ? await db.PropertyOffers.AsNoTracking().Where(o => o.Id == oid).Select(o => (OfferStatus?)o.Status).SingleOrDefaultAsync(ct) : null;
        var negotiationCode = c.NegotiationId is { } nid ? await db.Negotiations.AsNoTracking().Where(n => n.Id == nid).Select(n => n.Code).SingleOrDefaultAsync(ct) : null;
        var index = await db.AdjustmentIndexes.AsNoTracking().Where(i => i.Id == c.AdjustmentIndexId).Select(i => i.Name).SingleAsync(ct);
        var broker = await db.Users.AsNoTracking().Where(u => u.Id == c.BrokerId).Select(u => u.Name).SingleOrDefaultAsync(ct) ?? "—";

        var clientIds = c.Parties.Where(p => p.ClientId is not null).Select(p => p.ClientId!.Value)
            .Concat(c.Guarantees.Where(g => g.GuarantorClientId is not null).Select(g => g.GuarantorClientId!.Value)).Distinct().ToList();
        var clients = await db.Clients.IgnoreQueryFilters().AsNoTracking().Where(x => clientIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => new { x.Name, x.Document }, ct);
        var ownerIds = c.Parties.Where(p => p.OwnerId is not null).Select(p => p.OwnerId!.Value).Distinct().ToList();
        var owners = await db.Owners.IgnoreQueryFilters().AsNoTracking().Where(x => ownerIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => new { x.Name, x.Document }, ct);

        var parties = c.Parties.OrderBy(p => p.EndDate is null ? 0 : 1).ThenBy(p => p.Role).ThenByDescending(p => p.IsPrimary).ThenBy(p => p.Id)
            .Select(p =>
            {
                var (name, document) = p.ClientId is { } cid && clients.TryGetValue(cid, out var cl) ? (cl.Name, cl.Document)
                    : p.OwnerId is { } oid2 && owners.TryGetValue(oid2, out var ow) ? (ow.Name, ow.Document) : ("—", null);
                return new ContractPartyDto(p.Id, p.Role, p.ClientId, p.OwnerId, name, document is null ? null : RentalText.Document(document),
                    p.SharePercent, p.IsPrimary, p.StartDate, p.EndDate);
            }).ToList();
        var guarantees = c.Guarantees.OrderBy(g => g.Status == GuaranteeStatus.Vigente ? 0 : 1).ThenByDescending(g => g.Id)
            .Select(g => new GuaranteeDto(g.Id, g.Type, g.Amount, g.GuarantorClientId,
                g.GuarantorClientId is { } gc && clients.TryGetValue(gc, out var gcl) ? gcl.Name : null,
                g.Insurer, g.PolicyNumber, g.ValidFrom, g.ValidTo, g.Status, g.Notes, g.ExpiresSoon(today))).ToList();

        var open = await db.RentalCharges.AsNoTracking().Where(x => x.ContractId == c.Id && RentalText.OpenCharge.Contains(x.Status))
            .Select(x => new { x.DueDate, x.TotalAmount, x.PaidAmount }).ToListAsync(ct);
        var overdue = open.Where(x => x.DueDate < today).ToList();
        var financial = new ContractFinancialSummary(open.Count, overdue.Count, open.Sum(x => x.TotalAmount - x.PaidAmount),
            overdue.Sum(x => x.TotalAmount - x.PaidAmount));
        var pending = await db.RentalAdjustments.AsNoTracking()
            .Where(a => a.ContractId == c.Id && (a.Status == AdjustmentStatus.Proposto || a.Status == AdjustmentStatus.Aprovado))
            .Select(a => new { a.Id, a.Status }).FirstOrDefaultAsync(ct);

        return new ContractDetail(c.Id, c.Code, c.Status, c.PropertyId, property.Code, property.Title,
            VisitService.FormatAddress(property.Street, property.Number, property.District, property.City, property.State) ?? "—",
            c.OfferId, offerStatus, c.NegotiationId, negotiationCode, c.BrokerId, broker, c.StartDate, c.EndDate, c.InitialRent, c.CurrentRent, c.DueDay,
            c.AdjustmentIndexId, index, c.AdjustmentPeriodMonths, c.NextAdjustmentDate, c.LateFeePercent, c.InterestPercentMonthly, c.AdminFeePercent,
            c.ProRata, c.TenantPaysCondo, c.TenantPaysIptu, c.CondoAmount, c.IptuMonthlyAmount, c.Notes, c.SignedAt, c.ActivatedAt, c.TerminatedAt,
            c.TerminationReason, parties, guarantees, financial, pending?.Id, pending?.Status, c.CreatedAt, c.Version);
    }
}
