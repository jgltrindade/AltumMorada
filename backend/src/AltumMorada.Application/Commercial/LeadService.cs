using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Application.Properties;
using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Security;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using static AltumMorada.Application.Commercial.CommercialGuards;

namespace AltumMorada.Application.Commercial;

/// <summary>
/// CRM de leads (docs/business-rules.md §5): funil, histórico (notas manuais e automáticas), atribuição manual,
/// vínculo com cliente e disparo da roleta para leads sem responsável.
/// </summary>
public sealed class LeadService(
    IAppDbContext db,
    IAuditLogger audit,
    DataScope scope,
    TimeProvider clock,
    LeadDistributionService distribution,
    IValidator<LeadRequest> validator,
    IValidator<LeadNoteRequest> noteValidator)
{
    public const int BoardLimit = 50;

    public async Task<PagedResult<LeadListItem>> ListAsync(LeadListQuery query, CancellationToken ct)
    {
        var q = Filter(query.Search, query.Source, query.Interest, query.BrokerId, query.Unassigned);
        if (query.Stage is { } stage) q = q.Where(l => l.Stage == stage);
        var page = new PageRequest(query.Page, query.PageSize);
        var total = await q.CountAsync(ct);
        var items = await Project(q.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id)
            .Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)).ToListAsync(ct);
        return new PagedResult<LeadListItem>(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<LeadBoard> BoardAsync(LeadBoardQuery query, CancellationToken ct)
    {
        var q = Filter(query.Search, query.Source, query.Interest, query.BrokerId, query.Unassigned);
        var counts = await q.GroupBy(l => l.Stage).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var columns = new List<LeadBoardColumn>();
        foreach (var stage in Enum.GetValues<LeadStage>())
        {
            var items = counts.GetValueOrDefault(stage) == 0
                ? []
                : await Project(q.Where(l => l.Stage == stage).OrderByDescending(l => l.StageChangedAt).ThenByDescending(l => l.Id).Take(BoardLimit)).ToListAsync(ct);
            columns.Add(new LeadBoardColumn(stage, counts.GetValueOrDefault(stage), items));
        }
        return new LeadBoard(columns, BoardLimit);
    }

    public async Task<LeadDetail> GetAsync(long id, CancellationToken ct)
    {
        var lead = await scope.Leads(db.Leads.AsNoTracking()).SingleOrDefaultAsync(l => l.Id == id, ct) ?? throw new NotFoundException("Lead", id);
        return await ToDetailAsync(lead, ct);
    }

    public async Task<LeadDetail> CreateAsync(LeadRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        await EnsurePropertyAsync(request.PropertyId, ct);
        long? brokerId = null;
        if (request.AssignedBrokerId is { } requested)
        {
            if (!scope.Has(Permissions.LeadsAssign) && requested != scope.CurrentUserId)
                throw new ForbiddenException("Somente a gerência atribui leads a outros corretores.");
            await EnsureActiveBrokerAsync(requested, ct);
            brokerId = requested;
        }
        else if (!scope.All)
        {
            // Sem acesso a todos os registros, quem cadastra fica responsável (senão perderia acesso ao próprio lead).
            brokerId = scope.CurrentUserId;
        }

        var now = clock.UtcNow();
        var lead = new Lead(ToDetails(request), now);
        if (brokerId is { } b) lead.AssignTo(b, AssignmentMode.Manual, now);

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            db.Leads.Add(lead);
            await db.SaveChangesAsync(ct);
            if (!string.IsNullOrWhiteSpace(request.Notes))
                db.LeadNotes.Add(new LeadNote(lead.Id, LeadNoteKind.Nota, request.Notes, now, scope.UserIdOrNull));
            if (brokerId is { } assigned)
                db.LeadNotes.Add(new LeadNote(lead.Id, LeadNoteKind.Atribuicao, $"Atribuído a {await BrokerNameAsync(assigned, ct)} no cadastro.", now, scope.UserIdOrNull));
            audit.Log(AuditActions.Create, nameof(Lead), lead.Id.ToString(), $"Lead cadastrado: {lead.Name}",
                new { lead.Name, lead.Source, lead.Interest, lead.AssignedBrokerId });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        // Sem responsável: roleta (o lead pendente mais antigo é atendido primeiro).
        if (lead.AssignedBrokerId is null) await distribution.DistributePendingAsync(DistributionTrigger.LeadCriado, ct);
        return await ToDetailAsync(await db.Leads.AsNoTracking().SingleAsync(l => l.Id == lead.Id, ct), ct);
    }

    public async Task<LeadDetail> UpdateAsync(long id, LeadRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var lead = await LoadAsync(id, ct);
        EnsureVersion(lead.Version, request.Version, "O lead");
        if (request.PropertyId != lead.PropertyId) await EnsurePropertyAsync(request.PropertyId, ct);
        var before = Snapshot(lead);
        lead.Update(ToDetails(request));
        audit.Log(AuditActions.Update, nameof(Lead), lead.Id.ToString(), $"Lead alterado: {lead.Name}", new { before, after = Snapshot(lead) });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<LeadDetail> ChangeStageAsync(long id, LeadStageRequest request, CancellationToken ct)
    {
        var lead = await LoadAsync(id, ct);
        EnsureVersion(lead.Version, request.Version, "O lead");
        var now = clock.UtcNow();
        var from = lead.ChangeStage(request.Stage, request.LostReason, scope.Has(Permissions.LeadsAssign), now);
        var text = $"Etapa: {CommercialLabels.Stage(from)} → {CommercialLabels.Stage(lead.Stage)}"
                   + (lead.Stage == LeadStage.Perdido ? $". Motivo: {lead.LostReason}" : "");
        db.LeadNotes.Add(new LeadNote(lead.Id, LeadNoteKind.MudancaEtapa, text, now, scope.UserIdOrNull));
        audit.Log(AuditActions.StatusChanged, nameof(Lead), lead.Id.ToString(), $"Lead {lead.Name}: {text}",
            new { from, to = lead.Stage, lead.LostReason });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<LeadNoteDto> AddNoteAsync(long id, LeadNoteRequest request, CancellationToken ct)
    {
        await noteValidator.ValidateAndThrowAsync(request, ct);
        if (!await scope.Leads(db.Leads).AnyAsync(l => l.Id == id, ct)) throw new NotFoundException("Lead", id);
        var note = new LeadNote(id, request.Kind, request.Content, clock.UtcNow(), scope.UserIdOrNull);
        db.LeadNotes.Add(note);
        await db.SaveChangesAsync(ct);
        var name = note.CreatedById is { } u ? await db.Users.AsNoTracking().Where(x => x.Id == u).Select(x => x.Name).SingleOrDefaultAsync(ct) : null;
        return new LeadNoteDto(note.Id, note.Kind, note.Content, note.CreatedAt, note.CreatedById, name);
    }

    /// <summary>Atribuição manual (gerência): registrada em nota e auditoria; não altera cursor nem histórico da roleta.</summary>
    public async Task<LeadDetail> AssignAsync(long id, LeadAssignRequest request, CancellationToken ct)
    {
        var lead = await LoadAsync(id, ct);
        EnsureVersion(lead.Version, request.Version, "O lead");
        await EnsureActiveBrokerAsync(request.BrokerId, ct);
        var now = clock.UtcNow();
        var previous = lead.AssignTo(request.BrokerId, AssignmentMode.Manual, now);
        var newName = await BrokerNameAsync(request.BrokerId, ct);
        var text = previous is { } p
            ? $"Responsável alterado: {await BrokerNameAsync(p, ct)} → {newName} (atribuição manual)."
            : $"Atribuído manualmente a {newName}.";
        db.LeadNotes.Add(new LeadNote(lead.Id, LeadNoteKind.Atribuicao, text, now, scope.UserIdOrNull));
        audit.Log(CommercialAuditActions.LeadAssigned, nameof(Lead), lead.Id.ToString(), $"Lead {lead.Name}: {text}",
            new { from = previous, to = request.BrokerId });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// Vincula o cliente do lead. Cliente existente precisa estar no escopo do usuário ou ter o mesmo telefone/e-mail
    /// do lead (evita que o vínculo seja usado para ganhar acesso a clientes de outros corretores).
    /// </summary>
    public async Task<LeadDetail> LinkClientAsync(long id, LeadClientRequest request, CancellationToken ct)
    {
        var lead = await LoadAsync(id, ct);
        if (lead.ClientId is not null && await db.Negotiations.AnyAsync(n => n.LeadId == lead.Id, ct))
            throw new BusinessRuleException("leads.client_locked", "O lead já tem negociação; o cliente vinculado não pode ser trocado.");

        var now = clock.UtcNow();
        long clientId;
        string clientName;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (request.ClientId is { } existing)
        {
            if (existing == lead.ClientId) throw new BusinessRuleException("leads.same_client", "Este cliente já está vinculado.");
            var inScope = await scope.Clients(db.Clients).AnyAsync(c => c.Id == existing, ct);
            var matches = !inScope && (await MatchesAsync(lead, ct)).Any(m => m.Id == existing);
            if (!inScope && !matches) throw new NotFoundException("Cliente", existing);
            clientId = existing;
            clientName = await db.Clients.Where(c => c.Id == existing).Select(c => c.Name).SingleAsync(ct);
        }
        else
        {
            var client = new Client(PersonType.Fisica, lead.Name);
            client.Update(PersonType.Fisica, lead.Name, null, null, null, lead.Interest == LeadInterest.Compra, lead.Interest == LeadInterest.Locacao,
                false, false, lead.DesiredRegion is null ? null : $"Região de interesse: {lead.DesiredRegion}");
            var contacts = new List<(ContactType, string, bool, string?)>();
            if (lead.Phone is not null) contacts.Add((lead.Source == LeadSource.WhatsApp ? ContactType.WhatsApp : ContactType.Telefone, lead.Phone, true, null));
            if (lead.Email is not null) contacts.Add((ContactType.Email, lead.Email, true, null));
            client.SetContacts(contacts);
            db.Clients.Add(client);
            await db.SaveChangesAsync(ct);
            audit.Log(AuditActions.Create, nameof(Client), client.Id.ToString(), $"Cliente cadastrado a partir do lead: {client.Name}", new { lead = lead.Id });
            clientId = client.Id;
            clientName = client.Name;
        }

        lead.LinkClient(clientId);
        db.LeadNotes.Add(new LeadNote(lead.Id, LeadNoteKind.Nota, $"Cliente vinculado: {clientName}.", now, scope.UserIdOrNull));
        audit.Log(CommercialAuditActions.ClientLinked, nameof(Lead), lead.Id.ToString(), $"Lead {lead.Name} vinculado ao cliente {clientName}", new { clientId });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Clientes com o mesmo telefone ou e-mail do lead (apenas nome, para sugerir o vínculo).</summary>
    public async Task<IReadOnlyList<ClientMatch>> ClientMatchesAsync(long id, CancellationToken ct)
    {
        var lead = await scope.Leads(db.Leads.AsNoTracking()).SingleOrDefaultAsync(l => l.Id == id, ct) ?? throw new NotFoundException("Lead", id);
        return await MatchesAsync(lead, ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        var lead = await LoadAsync(id, ct);
        if (await db.Negotiations.AnyAsync(n => n.LeadId == id && n.Status != NegotiationStatus.Ganha && n.Status != NegotiationStatus.Perdida
                                                && n.Status != NegotiationStatus.Cancelada, ct))
            throw new BusinessRuleException("leads.has_open_negotiation", "O lead tem negociação em aberto; encerre-a antes de excluir.");
        lead.Delete(clock.UtcNow());
        audit.Log(AuditActions.Delete, nameof(Lead), lead.Id.ToString(), $"Lead excluído: {lead.Name}");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Disparo manual da roleta ("Distribuir pendentes").</summary>
    public async Task<DistributionResult> DistributePendingAsync(CancellationToken ct)
    {
        var distributed = await distribution.DistributePendingAsync(DistributionTrigger.Manual, ct);
        var brokers = await distribution.ValidBrokersAsync(clock.UtcNow(), ct);
        return new DistributionResult(distributed, await distribution.PendingCountAsync(ct), brokers.Count);
    }

    // ---------------- auxiliares ----------------

    private IQueryable<Lead> Filter(string? search, LeadSource? source, LeadInterest? interest, long? brokerId, bool? unassigned)
    {
        var q = scope.Leads(db.Leads.AsNoTracking());
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            var digits = ClientContact.NormalizePhone(s);
            var email = s.ToLowerInvariant();
            q = q.Where(l => l.Name.Contains(s) || (l.Email != null && l.Email.Contains(email))
                             || (digits.Length >= 4 && l.NormalizedPhone != null && l.NormalizedPhone.Contains(digits)));
        }
        if (source is { } src) q = q.Where(l => l.Source == src);
        if (interest is { } i) q = q.Where(l => l.Interest == i);
        if (brokerId is { } b) q = q.Where(l => l.AssignedBrokerId == b);
        if (unassigned == true) q = q.Where(l => l.AssignedBrokerId == null);
        return q;
    }

    private IQueryable<LeadListItem> Project(IQueryable<Lead> q)
    {
        var users = db.Users;
        var properties = db.Properties.IgnoreQueryFilters();
        return q.Select(l => new LeadListItem(l.Id, l.Name, l.Phone, l.Email, l.Source, l.Interest, l.Stage, l.AssignedBrokerId,
            users.Where(u => u.Id == l.AssignedBrokerId).Select(u => u.Name).FirstOrDefault(), l.AssignmentMode,
            properties.Where(p => p.Id == l.PropertyId).Select(p => p.Code).FirstOrDefault(), l.ClientId, l.CreatedAt, l.StageChangedAt, l.Version));
    }

    private async Task<Lead> LoadAsync(long id, CancellationToken ct) =>
        await scope.Leads(db.Leads).SingleOrDefaultAsync(l => l.Id == id, ct) ?? throw new NotFoundException("Lead", id);

    private async Task<List<ClientMatch>> MatchesAsync(Lead lead, CancellationToken ct)
    {
        var values = new[] { lead.NormalizedPhone, lead.Email }.Where(v => v is not null).Select(v => v!).ToList();
        if (values.Count == 0) return [];
        var rows = await db.Clients.AsNoTracking()
            .Where(c => c.Contacts.Any(k => values.Contains(k.NormalizedValue)))
            .OrderBy(c => c.Name).Take(10)
            .Select(c => new { c.Id, c.Name, Values = c.Contacts.Where(k => values.Contains(k.NormalizedValue)).Select(k => k.NormalizedValue).ToList() })
            .ToListAsync(ct);
        return rows.Select(r =>
        {
            var by = new List<string>();
            if (lead.NormalizedPhone is { } phone && r.Values.Contains(phone)) by.Add("telefone");
            if (lead.Email is { } email && r.Values.Contains(email)) by.Add("e-mail");
            return new ClientMatch(r.Id, r.Name, by);
        }).ToList();
    }

    private async Task EnsurePropertyAsync(long? propertyId, CancellationToken ct)
    {
        if (propertyId is { } id && !await db.Properties.AnyAsync(p => p.Id == id, ct))
            throw Invalid("PropertyId", "Imóvel não encontrado.");
    }

    private async Task EnsureActiveBrokerAsync(long brokerId, CancellationToken ct)
    {
        if (!await BrokerQueries.ActiveBrokers(db).AnyAsync(u => u.Id == brokerId, ct))
            throw Invalid("BrokerId", "Corretor não encontrado ou inativo.");
    }

    private Task<string> BrokerNameAsync(long id, CancellationToken ct) =>
        db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => u.Name).SingleAsync(ct);

    private static LeadDetails ToDetails(LeadRequest r) => new(r.Name, r.Phone, r.Email, r.Source, r.Interest, r.DesiredRegion,
        r.PriceMin, r.PriceMax, r.PropertyId);

    private static object Snapshot(Lead l) => new { l.Name, l.Phone, l.Email, l.Source, l.Interest, l.DesiredRegion, l.PriceMin, l.PriceMax, l.PropertyId };

    private async Task<LeadDetail> ToDetailAsync(Lead lead, CancellationToken ct)
    {
        var notes = await db.LeadNotes.AsNoTracking().Where(n => n.LeadId == lead.Id).OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Select(n => new { n.Id, n.Kind, n.Content, n.CreatedAt, n.CreatedById }).ToListAsync(ct);
        var distributionRow = await db.LeadDistributionHistory.AsNoTracking().Where(h => h.LeadId == lead.Id).SingleOrDefaultAsync(ct);
        var userIds = notes.Where(n => n.CreatedById is not null).Select(n => n.CreatedById!.Value)
            .Concat(new[] { lead.AssignedBrokerId, distributionRow?.BrokerId }.Where(x => x is not null).Select(x => x!.Value)).Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, ct);
        var property = lead.PropertyId is { } pid
            ? await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => p.Id == pid).Select(p => new { p.Code, p.Title }).SingleOrDefaultAsync(ct)
            : null;
        var clientName = lead.ClientId is { } cid
            ? await db.Clients.IgnoreQueryFilters().AsNoTracking().Where(c => c.Id == cid).Select(c => c.Name).SingleOrDefaultAsync(ct)
            : null;
        var properties = db.Properties.IgnoreQueryFilters();
        var negotiations = await scope.Negotiations(db.Negotiations.AsNoTracking()).Where(n => n.LeadId == lead.Id).OrderByDescending(n => n.Id)
            .Select(n => new NegotiationRef(n.Id, n.Code, n.Status, n.Type, properties.Where(p => p.Id == n.PropertyId).Select(p => p.Code).FirstOrDefault() ?? "—"))
            .ToListAsync(ct);

        return new LeadDetail(lead.Id, lead.Name, lead.Phone, lead.Email, lead.Source, lead.Interest, lead.DesiredRegion, lead.PriceMin, lead.PriceMax,
            lead.PropertyId, property?.Code, property?.Title, lead.ClientId, clientName, lead.Stage, lead.LostReason, lead.StageChangedAt,
            lead.AssignedBrokerId, lead.AssignedBrokerId is { } b ? users.GetValueOrDefault(b) : null, lead.AssignedAt, lead.AssignmentMode,
            distributionRow is null ? null : new LeadDistributionDto(distributionRow.BrokerId, users.GetValueOrDefault(distributionRow.BrokerId, "—"),
                distributionRow.QueuePosition, distributionRow.DistributedAt, distributionRow.Trigger),
            notes.Select(n => new LeadNoteDto(n.Id, n.Kind, n.Content, n.CreatedAt, n.CreatedById,
                n.CreatedById is { } u ? users.GetValueOrDefault(u) : null)).ToList(),
            negotiations, lead.CreatedAt, lead.UpdatedAt, lead.Version);
    }
}
