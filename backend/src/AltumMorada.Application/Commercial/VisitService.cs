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
/// Agenda de visitas (docs/business-rules.md §7). Sobreposição para o mesmo corretor é bloqueada sob bloqueio da linha
/// do corretor (serializa agendamentos concorrentes); para o mesmo imóvel, apenas aviso.
/// </summary>
public sealed class VisitService(
    IAppDbContext db,
    IAuditLogger audit,
    DataScope scope,
    TimeProvider clock,
    IValidator<VisitRequest> validator)
{
    private static readonly VisitStatus[] ActiveStatuses = [VisitStatus.Agendada, VisitStatus.Confirmada];
    private static readonly OfferStatus[] PublishedOffers = [OfferStatus.Disponivel, OfferStatus.Reservada];

    public async Task<PagedResult<VisitListItem>> ListAsync(VisitListQuery query, CancellationToken ct)
    {
        var q = scope.Visits(db.PropertyVisits.AsNoTracking());
        if (query.From is { } from) { var f = RequireUtc(from, "From"); q = q.Where(v => v.ScheduledEnd > f); }
        if (query.To is { } to) { var t = RequireUtc(to, "To"); q = q.Where(v => v.ScheduledStart < t); }
        if (query.BrokerId is { } b) q = q.Where(v => v.BrokerId == b);
        if (query.PropertyId is { } p) q = q.Where(v => v.PropertyId == p);
        if (query.ClientId is { } c) q = q.Where(v => v.ClientId == c);
        if (query.NegotiationId is { } n) q = q.Where(v => v.NegotiationId == n);
        if (query.LeadId is { } l) q = q.Where(v => v.LeadId == l);
        if (query.Status is { } s) q = q.Where(v => v.Status == s);

        var page = new PageRequest(query.Page, query.PageSize);
        var total = await q.CountAsync(ct);
        var items = await Project(q.OrderBy(v => v.ScheduledStart).ThenBy(v => v.Id)
            .Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize), ct);
        return new PagedResult<VisitListItem>(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<VisitListItem> GetAsync(long id, CancellationToken ct)
    {
        var items = await Project(scope.Visits(db.PropertyVisits.AsNoTracking()).Where(v => v.Id == id), ct);
        return items.SingleOrDefault() ?? throw new NotFoundException("Visita", id);
    }

    internal Task<List<VisitListItem>> ListForNegotiationAsync(long negotiationId, CancellationToken ct) =>
        Project(db.PropertyVisits.AsNoTracking().Where(v => v.NegotiationId == negotiationId).OrderByDescending(v => v.ScheduledStart), ct);

    public async Task<VisitResult> CreateAsync(VisitRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var start = RequireUtc(request.ScheduledStart, "ScheduledStart");
        var end = RequireUtc(request.ScheduledEnd, "ScheduledEnd");
        var brokerId = await ResolveBrokerAsync(request.BrokerId, ct);
        await EnsurePropertyAsync(request.PropertyId, ct);
        if (!await scope.Clients(db.Clients).AnyAsync(c => c.Id == request.ClientId, ct)) throw Invalid("ClientId", "Cliente não encontrado.");

        if (request.NegotiationId is { } negotiationId)
        {
            var n = await scope.Negotiations(db.Negotiations.AsNoTracking()).Where(x => x.Id == negotiationId)
                        .Select(x => new { x.PropertyId, x.ClientId, x.Status }).SingleOrDefaultAsync(ct)
                    ?? throw Invalid("NegotiationId", "Negociação não encontrada.");
            if (n.PropertyId != request.PropertyId || n.ClientId != request.ClientId)
                throw Invalid("NegotiationId", "Imóvel e cliente devem ser os da negociação.");
            if (!NegotiationStatuses.IsOpen(n.Status)) throw new BusinessRuleException("visits.negotiation_closed", "A negociação está encerrada.");
        }

        var now = clock.UtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        Lead? lead = null;
        if (request.LeadId is { } leadId)
        {
            lead = await scope.Leads(db.Leads).SingleOrDefaultAsync(x => x.Id == leadId, ct) ?? throw Invalid("LeadId", "Lead não encontrado.");
            if (lead.ClientId is { } linked && linked != request.ClientId)
                throw Invalid("LeadId", "O cliente informado é diferente do cliente vinculado ao lead.");
        }

        await LockBrokerAsync(brokerId, ct);
        var visit = new PropertyVisit(request.PropertyId, request.ClientId, brokerId, request.NegotiationId, request.LeadId, start, end, request.Notes, now);
        await EnsureNoBrokerOverlapAsync(brokerId, start, end, null, ct);
        var warnings = await PropertyWarningsAsync(request.PropertyId, start, end, null, ct);
        db.PropertyVisits.Add(visit);

        if (lead is not null)
        {
            if (lead.ClientId is null) lead.LinkClient(request.ClientId);
            var from = lead.Stage;
            var when = BusinessClock.FormatBusiness(start);
            db.LeadNotes.Add(lead.AdvanceTo(LeadStage.VisitaAgendada, now)
                ? new LeadNote(lead.Id, LeadNoteKind.MudancaEtapa,
                    $"Etapa: {CommercialLabels.Stage(from)} → {CommercialLabels.Stage(lead.Stage)} (visita agendada para {when}).", now, scope.UserIdOrNull)
                : new LeadNote(lead.Id, LeadNoteKind.Nota, $"Visita agendada para {when}.", now, scope.UserIdOrNull));
        }
        await db.SaveChangesAsync(ct);
        audit.Log(CommercialAuditActions.VisitScheduled, nameof(PropertyVisit), visit.Id.ToString(),
            $"Visita agendada para {BusinessClock.FormatBusiness(start)}", new { visit.PropertyId, visit.ClientId, visit.BrokerId, start, end });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new VisitResult(await GetAsync(visit.Id, ct), warnings);
    }

    public async Task<VisitResult> RescheduleAsync(long id, VisitRescheduleRequest request, CancellationToken ct)
    {
        var start = RequireUtc(request.ScheduledStart, "ScheduledStart");
        var end = RequireUtc(request.ScheduledEnd, "ScheduledEnd");
        if (request.Notes is { Length: > 1000 }) throw Invalid("Notes", "Observações: máximo de 1000 caracteres.");
        var current = await scope.Visits(db.PropertyVisits.AsNoTracking()).Where(v => v.Id == id).Select(v => (long?)v.BrokerId).SingleOrDefaultAsync(ct)
                      ?? throw new NotFoundException("Visita", id);
        var brokerId = request.BrokerId is { } b && b != current ? await ResolveBrokerAsync(b, ct) : current;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockBrokerAsync(brokerId, ct);
        var visit = await scope.Visits(db.PropertyVisits).SingleOrDefaultAsync(v => v.Id == id, ct) ?? throw new NotFoundException("Visita", id);
        EnsureVersion(visit.Version, request.Version, "A visita");
        var before = new { visit.BrokerId, visit.ScheduledStart, visit.ScheduledEnd };
        visit.Reschedule(brokerId, start, end, request.Notes, clock.UtcNow());
        await EnsureNoBrokerOverlapAsync(brokerId, start, end, id, ct);
        var warnings = await PropertyWarningsAsync(visit.PropertyId, start, end, id, ct);
        audit.Log(CommercialAuditActions.VisitRescheduled, nameof(PropertyVisit), id.ToString(),
            $"Visita reagendada para {BusinessClock.FormatBusiness(start)}", new { before, after = new { visit.BrokerId, start, end } });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new VisitResult(await GetAsync(id, ct), warnings);
    }

    public async Task<VisitListItem> ChangeStatusAsync(long id, VisitStatusRequest request, CancellationToken ct)
    {
        if (request.Result is { Length: > 500 }) throw Invalid("Result", "Resultado: máximo de 500 caracteres.");
        if (request.Feedback is { Length: > 2000 }) throw Invalid("Feedback", "Feedback: máximo de 2000 caracteres.");
        var visit = await scope.Visits(db.PropertyVisits).SingleOrDefaultAsync(v => v.Id == id, ct) ?? throw new NotFoundException("Visita", id);
        EnsureVersion(visit.Version, request.Version, "A visita");
        var from = visit.Status;
        visit.ChangeStatus(request.Status, request.Result, request.Feedback, clock.UtcNow());
        audit.Log(AuditActions.StatusChanged, nameof(PropertyVisit), id.ToString(), $"Visita: {from} → {visit.Status}",
            new { from, to = visit.Status, visit.Result });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---------------- auxiliares ----------------

    private Task LockBrokerAsync(long brokerId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT Id FROM Users WHERE Id = {brokerId} FOR UPDATE", ct);

    private async Task EnsureNoBrokerOverlapAsync(long brokerId, DateTime start, DateTime end, long? exceptId, CancellationToken ct)
    {
        var clash = await db.PropertyVisits.AsNoTracking()
            .Where(v => v.BrokerId == brokerId && v.Id != exceptId && ActiveStatuses.Contains(v.Status) && v.ScheduledStart < end && start < v.ScheduledEnd)
            .OrderBy(v => v.ScheduledStart).Select(v => new { v.ScheduledStart, v.ScheduledEnd }).FirstOrDefaultAsync(ct);
        if (clash is not null)
            throw new BusinessRuleException("visits.broker_overlap",
                $"O corretor já tem visita de {BusinessClock.FormatBusiness(clash.ScheduledStart)} a {BusinessClock.ToBusinessTime(clash.ScheduledEnd):HH:mm}.");
    }

    private async Task<List<string>> PropertyWarningsAsync(long propertyId, DateTime start, DateTime end, long? exceptId, CancellationToken ct)
    {
        var count = await db.PropertyVisits.AsNoTracking()
            .CountAsync(v => v.PropertyId == propertyId && v.Id != exceptId && ActiveStatuses.Contains(v.Status) && v.ScheduledStart < end && start < v.ScheduledEnd, ct);
        return count == 0 ? [] : [$"Há {count} outra(s) visita(s) neste imóvel no mesmo horário."];
    }

    /// <summary>Imóvel no escopo do usuário ou com oferta publicada (qualquer corretor pode levar cliente a imóvel à venda/locação).</summary>
    private async Task EnsurePropertyAsync(long propertyId, CancellationToken ct)
    {
        var offers = db.PropertyOffers;
        var visible = await scope.Properties(db.Properties).AnyAsync(p => p.Id == propertyId, ct)
                      || await db.Properties.AnyAsync(p => p.Id == propertyId
                                                           && offers.Any(o => o.PropertyId == p.Id && PublishedOffers.Contains(o.Status)), ct);
        if (!visible) throw Invalid("PropertyId", "Imóvel não encontrado ou sem oferta disponível.");
    }

    private async Task<long> ResolveBrokerAsync(long? requested, CancellationToken ct)
    {
        var brokerId = requested ?? scope.CurrentUserId;
        if (!scope.All && brokerId != scope.CurrentUserId)
            throw new ForbiddenException("Você só pode agendar visitas para si mesmo.");
        if (!await BrokerQueries.ActiveBrokers(db).AnyAsync(u => u.Id == brokerId, ct))
            throw Invalid("BrokerId", requested is null ? "Informe o corretor da visita." : "Corretor não encontrado ou inativo.");
        return brokerId;
    }

    private async Task<List<VisitListItem>> Project(IQueryable<PropertyVisit> q, CancellationToken ct)
    {
        var properties = db.Properties.IgnoreQueryFilters();
        var clients = db.Clients.IgnoreQueryFilters();
        var users = db.Users;
        var negotiations = db.Negotiations;
        var rows = await q.Select(v => new
        {
            Visit = v,
            Property = properties.Where(p => p.Id == v.PropertyId)
                .Select(p => new { p.Code, p.Title, p.Address.Street, p.Address.Number, p.Address.District, p.Address.City, p.Address.State }).FirstOrDefault(),
            ClientName = clients.Where(c => c.Id == v.ClientId).Select(c => c.Name).FirstOrDefault(),
            BrokerName = users.Where(u => u.Id == v.BrokerId).Select(u => u.Name).FirstOrDefault(),
            NegotiationCode = negotiations.Where(n => n.Id == v.NegotiationId).Select(n => n.Code).FirstOrDefault(),
        }).ToListAsync(ct);

        return rows.Select(r => new VisitListItem(r.Visit.Id, r.Visit.PropertyId, r.Property?.Code ?? "—", r.Property?.Title ?? "—",
            r.Property is null ? null : FormatAddress(r.Property.Street, r.Property.Number, r.Property.District, r.Property.City, r.Property.State),
            r.Visit.ClientId, r.ClientName ?? "—", r.Visit.BrokerId, r.BrokerName ?? "—", r.Visit.NegotiationId, r.NegotiationCode, r.Visit.LeadId,
            r.Visit.ScheduledStart, r.Visit.ScheduledEnd, r.Visit.Status, r.Visit.Result, r.Visit.Feedback, r.Visit.Notes, r.Visit.Version)).ToList();
    }

    internal static string? FormatAddress(string? street, string? number, string? district, string? city, string? state)
    {
        var line = string.Join(", ", new[] { street, number }.Where(s => !string.IsNullOrWhiteSpace(s)));
        var place = string.Join(" — ", new[] { district, string.Join("/", new[] { city, state }.Where(s => !string.IsNullOrWhiteSpace(s))) }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
        var full = string.Join(" · ", new[] { line, place }.Where(s => s.Length > 0));
        return full.Length == 0 ? null : full;
    }
}
