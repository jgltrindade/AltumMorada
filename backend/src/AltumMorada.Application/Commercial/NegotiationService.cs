using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Application.Properties;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Properties;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using static AltumMorada.Application.Commercial.CommercialGuards;

namespace AltumMorada.Application.Commercial;

/// <summary>
/// Negociações e propostas (docs/business-rules.md §7). Operações que mudam situação rodam em transação com a linha da
/// negociação bloqueada; a conversão em venda bloqueia também o imóvel (oferta → Vendida).
/// </summary>
public sealed class NegotiationService(
    IAppDbContext db,
    IAuditLogger audit,
    DataScope scope,
    CodeGenerator codes,
    TimeProvider clock,
    VisitService visits,
    IValidator<NegotiationRequest> validator,
    IValidator<ProposalRequest> proposalValidator)
{
    private static readonly OfferStatus[] NegotiableOffers = [OfferStatus.Disponivel, OfferStatus.Reservada];
    private static readonly NegotiationStatus[] OpenStatuses = [NegotiationStatus.Aberta, NegotiationStatus.EmAndamento, NegotiationStatus.Proposta];

    public async Task<PagedResult<NegotiationListItem>> ListAsync(NegotiationListQuery query, CancellationToken ct)
    {
        var q = scope.Negotiations(db.Negotiations.AsNoTracking());
        var clients = db.Clients.IgnoreQueryFilters();
        var properties = db.Properties.IgnoreQueryFilters();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(n => n.Code.Contains(s)
                             || clients.Any(c => c.Id == n.ClientId && c.Name.Contains(s))
                             || properties.Any(p => p.Id == n.PropertyId && (p.Code.Contains(s) || p.Title.Contains(s))));
        }
        if (query.Status is { } status) q = q.Where(n => n.Status == status);
        if (query.OpenOnly == true) q = q.Where(n => OpenStatuses.Contains(n.Status));
        if (query.Type is { } type) q = q.Where(n => n.Type == type);
        if (query.BrokerId is { } broker) q = q.Where(n => n.BrokerId == broker);
        if (query.ClientId is { } client) q = q.Where(n => n.ClientId == client);
        if (query.PropertyId is { } property) q = q.Where(n => n.PropertyId == property);
        if (query.LeadId is { } lead) q = q.Where(n => n.LeadId == lead);

        var page = new PageRequest(query.Page, query.PageSize);
        var total = await q.CountAsync(ct);
        var offers = db.PropertyOffers;
        var users = db.Users;
        var items = await q.OrderByDescending(n => n.OpenedAt).ThenByDescending(n => n.Id)
            .Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(n => new NegotiationListItem(n.Id, n.Code, n.Type, n.Status, n.ClientId,
                clients.Where(c => c.Id == n.ClientId).Select(c => c.Name).FirstOrDefault() ?? "—",
                n.PropertyId,
                properties.Where(p => p.Id == n.PropertyId).Select(p => p.Code).FirstOrDefault() ?? "—",
                properties.Where(p => p.Id == n.PropertyId).Select(p => p.Title).FirstOrDefault() ?? "—",
                offers.Where(o => o.Id == n.OfferId).Select(o => o.Price).FirstOrDefault(),
                n.TargetAmount, n.ClosedAmount, n.BrokerId,
                users.Where(u => u.Id == n.BrokerId).Select(u => u.Name).FirstOrDefault() ?? "—",
                n.OpenedAt, n.ClosedAt, n.Version))
            .ToListAsync(ct);
        return new PagedResult<NegotiationListItem>(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<NegotiationDetail> GetAsync(long id, CancellationToken ct)
    {
        var n = await scope.Negotiations(db.Negotiations.AsNoTracking())
                    .Include(x => x.Proposals).ThenInclude(p => p.Events).AsSplitQuery()
                    .SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException("Negociação", id);
        return await ToDetailAsync(n, ct);
    }

    /// <summary>Ofertas disponíveis/reservadas para iniciar negociação (qualquer corretor pode negociar o que está à venda/locação).</summary>
    public async Task<IReadOnlyList<AvailableOffer>> AvailableOffersAsync(AvailableOfferQuery query, CancellationToken ct)
    {
        var q = db.PropertyOffers.AsNoTracking().Where(o => NegotiableOffers.Contains(o.Status));
        if (query.Purpose is { } purpose) q = q.Where(o => o.Purpose == purpose);
        var properties = db.Properties;
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(o => properties.Any(p => p.Id == o.PropertyId && (p.Code.Contains(s) || p.Title.Contains(s)
                                                                       || (p.Address.District != null && p.Address.District.Contains(s))
                                                                       || (p.Address.City != null && p.Address.City.Contains(s)))));
        }
        return await q.Where(o => properties.Any(p => p.Id == o.PropertyId))
            .OrderByDescending(o => o.Id).Take(30)
            .Select(o => new AvailableOffer(o.Id, o.PropertyId,
                properties.Where(p => p.Id == o.PropertyId).Select(p => p.Code).First(),
                properties.Where(p => p.Id == o.PropertyId).Select(p => p.Title).First(),
                properties.Where(p => p.Id == o.PropertyId).Select(p => p.Address.District).First(),
                properties.Where(p => p.Id == o.PropertyId).Select(p => p.Address.City).First(),
                o.Purpose, o.Price, o.Status))
            .ToListAsync(ct);
    }

    public async Task<NegotiationDetail> CreateAsync(NegotiationRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        if (!await scope.Clients(db.Clients).AnyAsync(c => c.Id == request.ClientId, ct))
            throw Invalid("ClientId", "Cliente não encontrado.");
        var brokerId = await ResolveBrokerAsync(request.BrokerId, ct);
        var propertyId = await db.PropertyOffers.AsNoTracking().Where(o => o.Id == request.OfferId).Select(o => (long?)o.PropertyId).SingleOrDefaultAsync(ct)
                         ?? throw Invalid("OfferId", "Oferta não encontrada.");

        var now = clock.UtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockPropertyAsync(propertyId, ct);
        var offer = await db.PropertyOffers.AsNoTracking().SingleAsync(o => o.Id == request.OfferId, ct);
        if (!NegotiableOffers.Contains(offer.Status))
            throw new BusinessRuleException("negotiations.offer_unavailable", "A oferta precisa estar disponível ou reservada.");
        if (!Negotiation.TypeMatchesOffer(request.Type, offer.Purpose))
            throw new BusinessRuleException("negotiations.type_mismatch",
                offer.Purpose == OfferPurpose.Locacao ? "Oferta de locação aceita apenas negociação de locação." : "Oferta de venda aceita negociação de compra ou venda.");
        if (await db.Negotiations.AnyAsync(n => n.ClientId == request.ClientId && n.OfferId == request.OfferId && OpenStatuses.Contains(n.Status), ct))
            throw new BusinessRuleException("negotiations.duplicate_open", "Já existe negociação em aberto deste cliente para esta oferta.");

        Lead? lead = null;
        if (request.LeadId is { } leadId)
        {
            lead = await scope.Leads(db.Leads).SingleOrDefaultAsync(l => l.Id == leadId, ct) ?? throw Invalid("LeadId", "Lead não encontrado.");
            if (LeadStages.IsClosed(lead.Stage)) throw new BusinessRuleException("negotiations.lead_closed", "O lead está encerrado (ganho ou perdido).");
            if (lead.ClientId is { } linked && linked != request.ClientId)
                throw new BusinessRuleException("negotiations.lead_client_mismatch", "O cliente informado é diferente do cliente vinculado ao lead.");
        }

        var code = await codes.NextAsync(Sequences.Negotiation, "NG", ct);
        var negotiation = new Negotiation(code, request.ClientId, propertyId, offer.Id, brokerId, request.LeadId, request.Type,
            request.TargetAmount, request.Notes, now);
        db.Negotiations.Add(negotiation);
        if (lead is not null)
        {
            if (lead.ClientId is null) lead.LinkClient(request.ClientId);
            var from = lead.Stage;
            if (lead.AdvanceTo(LeadStage.EmContato, now))
                db.LeadNotes.Add(StageNote(lead.Id, from, lead.Stage, $"negociação {code} iniciada", now));
            else
                db.LeadNotes.Add(new LeadNote(lead.Id, LeadNoteKind.Nota, $"Negociação {code} iniciada.", now, scope.UserIdOrNull));
        }
        await db.SaveChangesAsync(ct);
        audit.Log(AuditActions.Create, nameof(Negotiation), negotiation.Id.ToString(), $"Negociação {code} aberta",
            new { negotiation.ClientId, negotiation.PropertyId, negotiation.OfferId, negotiation.Type, negotiation.BrokerId, negotiation.TargetAmount });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(negotiation.Id, ct);
    }

    public async Task<NegotiationDetail> UpdateAsync(long id, NegotiationUpdateRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var n = await LockAndLoadAsync(id, ct);
        EnsureVersion(n.Version, request.Version, "A negociação");
        var brokerId = request.BrokerId is { } b && b != n.BrokerId ? await ResolveBrokerAsync(b, ct) : n.BrokerId;
        var before = new { n.TargetAmount, n.Notes, n.BrokerId };
        n.Update(request.TargetAmount, request.Notes, brokerId);
        audit.Log(AuditActions.Update, nameof(Negotiation), n.Id.ToString(), $"Negociação {n.Code} alterada",
            new { before, after = new { n.TargetAmount, n.Notes, n.BrokerId } });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<NegotiationDetail> ChangeStatusAsync(long id, NegotiationStatusRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var n = await LockAndLoadAsync(id, ct);
        EnsureVersion(n.Version, request.Version, "A negociação");
        var from = n.Status;
        n.ChangeStatus(request.Status, request.Reason, clock.UtcNow(), scope.UserIdOrNull);
        audit.Log(AuditActions.StatusChanged, nameof(Negotiation), n.Id.ToString(), $"Negociação {n.Code}: {from} → {n.Status}",
            new { from, to = n.Status, n.LostReason });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---------------- Propostas ----------------

    public async Task<NegotiationDetail> AddProposalAsync(long id, ProposalRequest request, CancellationToken ct)
    {
        await proposalValidator.ValidateAndThrowAsync(request, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var n = await LockAndLoadAsync(id, ct);
        var now = clock.UtcNow();
        n.ExpireProposals(clock.Today(), now, scope.UserIdOrNull);
        var proposal = n.AddProposal(request.Amount, request.Conditions, request.PaymentMethod, request.ValidUntil, request.Send,
            clock.Today(), now, scope.UserIdOrNull);
        await AdvanceLeadAsync(n, LeadStage.Proposta, $"proposta de {request.Amount:N2} registrada na negociação {n.Code}", now, ct);
        await db.SaveChangesAsync(ct);
        audit.Log(CommercialAuditActions.ProposalCreated, nameof(Proposal), proposal.Id.ToString(),
            $"Proposta registrada na negociação {n.Code}: {proposal.Amount:N2}", new { negotiation = n.Id, proposal.Amount, proposal.Status, proposal.ValidUntil });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<NegotiationDetail> UpdateProposalAsync(long id, long proposalId, ProposalRequest request, CancellationToken ct)
    {
        await proposalValidator.ValidateAndThrowAsync(request, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var n = await LockAndLoadAsync(id, ct);
        EnsureVersion(n.FindProposal(proposalId).Version, request.Version, "A proposta");
        n.UpdateProposal(proposalId, request.Amount, request.Conditions, request.PaymentMethod, request.ValidUntil, clock.Today());
        audit.Log(AuditActions.Update, nameof(Proposal), proposalId.ToString(), $"Rascunho de proposta alterado na negociação {n.Code}",
            new { request.Amount, request.PaymentMethod, request.ValidUntil });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<NegotiationDetail> ChangeProposalStatusAsync(long id, long proposalId, ProposalStatusRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var n = await LockAndLoadAsync(id, ct);
        var proposal = n.FindProposal(proposalId);
        EnsureVersion(proposal.Version, request.Version, "A proposta");
        var from = proposal.Status;
        var now = clock.UtcNow();
        var affected = n.ChangeProposalStatus(proposalId, request.Status, request.Amount, request.Comment, clock.Today(), now, scope.UserIdOrNull);
        audit.Log(CommercialAuditActions.ProposalStatusChanged, nameof(Proposal), proposalId.ToString(),
            $"Proposta da negociação {n.Code}: {from} → {proposal.Status}",
            new { from, to = proposal.Status, proposal.Amount, rejected = affected.Select(p => p.Id) });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// Converte em venda: exige proposta aceita; negociação → Ganha (valor/data), oferta → Vendida, lead → Ganho e
    /// demais negociações em aberto das ofertas encerradas → Perdida. Locação é convertida pelo contrato (Fase 6).
    /// </summary>
    public async Task<NegotiationDetail> ConvertSaleAsync(long id, ConvertSaleRequest request, CancellationToken ct)
    {
        var header = await scope.Negotiations(db.Negotiations.AsNoTracking()).Where(x => x.Id == id)
                         .Select(x => new { x.PropertyId, x.Type }).SingleOrDefaultAsync(ct)
                     ?? throw new NotFoundException("Negociação", id);
        if (header.Type == NegotiationType.Locacao)
            throw new BusinessRuleException("negotiations.rental_conversion", "Negociação de locação é convertida ao cadastrar o contrato de locação.");

        var now = clock.UtcNow();
        var today = clock.Today();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockPropertyAsync(header.PropertyId, ct);
        var n = await LockAndLoadAsync(id, ct);
        EnsureVersion(n.Version, request.Version, "A negociação");
        var accepted = n.Win(now);

        var property = await db.Properties.Include(p => p.Offers).SingleAsync(p => p.Id == n.PropertyId, ct);
        var closedOffers = property.ChangeOfferStatus(n.OfferId, OfferStatus.Vendida, today, now).Select(o => o.Id).Append(n.OfferId).ToList();

        var others = await db.Negotiations.Include(x => x.Proposals)
            .Where(x => x.Id != n.Id && closedOffers.Contains(x.OfferId) && OpenStatuses.Contains(x.Status)).ToListAsync(ct);
        foreach (var other in others)
            other.LoseBecauseOfferClosed($"Imóvel vendido na negociação {n.Code}.", now, scope.UserIdOrNull);

        await AdvanceLeadAsync(n, LeadStage.Ganho, $"venda concluída na negociação {n.Code}", now, ct);
        audit.Log(CommercialAuditActions.SaleConverted, nameof(Negotiation), n.Id.ToString(),
            $"Negociação {n.Code} convertida em venda: {accepted.Amount:N2} ({property.Code})",
            new { proposal = accepted.Id, accepted.Amount, offer = n.OfferId, property = property.Code, lost = others.Select(o => o.Code) });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// Conversão de locação, chamada na ativação do contrato (dentro da transação do chamador, com o imóvel já bloqueado):
    /// negociação de origem → Ganha (exige proposta aceita), lead → Ganho e demais negociações em aberto das ofertas
    /// encerradas → Perdida.
    /// </summary>
    internal async Task CloseForRentalAsync(long? negotiationId, IReadOnlyCollection<long> closedOfferIds, string contractCode, CancellationToken ct)
    {
        var now = clock.UtcNow();
        if (negotiationId is { } nid)
        {
            var n = await LockAndLoadAsync(nid, ct, scoped: false);
            if (n.Type != NegotiationType.Locacao)
                throw new BusinessRuleException("contracts.negotiation_type", "A negociação de origem não é de locação.");
            var accepted = n.Win(now);
            await AdvanceLeadAsync(n, LeadStage.Ganho, $"contrato de locação {contractCode} ativado", now, ct);
            audit.Log(CommercialAuditActions.RentalConverted, nameof(Negotiation), n.Id.ToString(),
                $"Negociação {n.Code} convertida no contrato de locação {contractCode}: {accepted.Amount:N2}",
                new { proposal = accepted.Id, accepted.Amount, contract = contractCode });
        }
        if (closedOfferIds.Count == 0) return;
        var exceptId = negotiationId ?? 0;
        var others = await db.Negotiations.Include(x => x.Proposals)
            .Where(x => x.Id != exceptId && closedOfferIds.Contains(x.OfferId) && OpenStatuses.Contains(x.Status)).ToListAsync(ct);
        foreach (var other in others)
            other.LoseBecauseOfferClosed($"Imóvel alugado no contrato {contractCode}.", now, scope.UserIdOrNull);
    }

    // ---------------- auxiliares ----------------

    /// <summary>Bloqueia a linha da negociação (FOR UPDATE) e a carrega com as propostas. Exige transação.</summary>
    private async Task<Negotiation> LockAndLoadAsync(long id, CancellationToken ct, bool scoped = true)
    {
        await db.Database.ExecuteSqlAsync($"SELECT Id FROM Negotiations WHERE Id = {id} FOR UPDATE", ct);
        return await (scoped ? scope.Negotiations(db.Negotiations) : db.Negotiations).Include(x => x.Proposals).SingleOrDefaultAsync(x => x.Id == id, ct)
               ?? throw new NotFoundException("Negociação", id);
    }

    private Task LockPropertyAsync(long propertyId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT Id FROM Properties WHERE Id = {propertyId} FOR UPDATE", ct);

    /// <summary>Corretor da negociação: quem não tem acesso a todos os registros só pode indicar a si mesmo.</summary>
    private async Task<long> ResolveBrokerAsync(long? requested, CancellationToken ct)
    {
        var brokerId = requested ?? scope.CurrentUserId;
        if (!scope.All && brokerId != scope.CurrentUserId)
            throw new ForbiddenException("Você só pode indicar a si mesmo como corretor da negociação.");
        if (!await BrokerQueries.ActiveBrokers(db).AnyAsync(u => u.Id == brokerId, ct))
            throw Invalid("BrokerId", requested is null ? "Informe o corretor da negociação." : "Corretor não encontrado ou inativo.");
        return brokerId;
    }

    private async Task AdvanceLeadAsync(Negotiation n, LeadStage stage, string reason, DateTime now, CancellationToken ct)
    {
        if (n.LeadId is not { } leadId) return;
        var lead = await db.Leads.SingleOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null) return;
        var from = lead.Stage;
        if (lead.AdvanceTo(stage, now)) db.LeadNotes.Add(StageNote(lead.Id, from, lead.Stage, reason, now));
    }

    private LeadNote StageNote(long leadId, LeadStage from, LeadStage to, string reason, DateTime now) =>
        new(leadId, LeadNoteKind.MudancaEtapa, $"Etapa: {CommercialLabels.Stage(from)} → {CommercialLabels.Stage(to)} ({reason}).", now, scope.UserIdOrNull);

    private async Task<NegotiationDetail> ToDetailAsync(Negotiation n, CancellationToken ct)
    {
        var today = clock.Today();
        var client = await db.Clients.IgnoreQueryFilters().AsNoTracking().Where(c => c.Id == n.ClientId).Select(c => c.Name).SingleAsync(ct);
        var property = await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => p.Id == n.PropertyId)
            .Select(p => new { p.Code, p.Title, p.Address.Street, p.Address.Number, p.Address.District, p.Address.City, p.Address.State }).SingleAsync(ct);
        var offer = await db.PropertyOffers.AsNoTracking().Where(o => o.Id == n.OfferId).Select(o => new { o.Purpose, o.Price, o.Status }).SingleAsync(ct);
        var leadName = n.LeadId is { } lid ? await db.Leads.IgnoreQueryFilters().AsNoTracking().Where(l => l.Id == lid).Select(l => l.Name).SingleOrDefaultAsync(ct) : null;
        var userIds = n.Proposals.SelectMany(p => p.Events).Where(e => e.CreatedById is not null).Select(e => e.CreatedById!.Value).Append(n.BrokerId).Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, ct);
        var visitList = await visits.ListForNegotiationAsync(n.Id, ct);

        var proposals = n.Proposals.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
            .Select(p => new ProposalDto(p.Id, p.Amount, p.Conditions, p.PaymentMethod, p.ValidUntil, p.Status, p.EffectiveStatus(today), p.CreatedAt,
                p.Events.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id)
                    .Select(e => new ProposalEventDto(e.Id, e.FromStatus, e.ToStatus, e.Amount, e.Comment, e.CreatedAt,
                        e.CreatedById is { } u ? users.GetValueOrDefault(u) : null)).ToList(),
                p.Version))
            .ToList();

        return new NegotiationDetail(n.Id, n.Code, n.Type, n.Status, n.ClientId, client, n.PropertyId, property.Code, property.Title,
            VisitService.FormatAddress(property.Street, property.Number, property.District, property.City, property.State),
            n.OfferId, offer.Purpose, offer.Price, offer.Status, n.BrokerId, users.GetValueOrDefault(n.BrokerId, "—"), n.LeadId, leadName,
            n.TargetAmount, n.OpenedAt, n.ClosedAt, n.ClosedAmount, n.LostReason, n.Notes, proposals, visitList, n.CreatedAt, n.Version);
    }
}
