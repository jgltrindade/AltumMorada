using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Commercial;

/// <summary>
/// Negociação de um cliente sobre uma oferta de imóvel, com suas propostas (docs/business-rules.md §7).
/// Agregado: aceitar uma proposta recusa as demais em aberto; propostas vencidas passam a Expirada ao alterar.
/// </summary>
public class Negotiation : Entity, IAuditable, IVersioned
{
    private readonly List<Proposal> _proposals = [];

    public string Code { get; private set; } = null!;
    public long ClientId { get; private set; }
    public long PropertyId { get; private set; }
    public long OfferId { get; private set; }
    public long BrokerId { get; private set; }
    public long? LeadId { get; private set; }
    public NegotiationType Type { get; private set; }
    public decimal? TargetAmount { get; private set; }
    public NegotiationStatus Status { get; private set; }
    public DateTime OpenedAt { get; private set; }
    public DateTime? ClosedAt { get; private set; }
    public decimal? ClosedAmount { get; private set; }
    public string? LostReason { get; private set; }
    public string? Notes { get; private set; }

    public IReadOnlyCollection<Proposal> Proposals => _proposals;

    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    public bool IsOpen => NegotiationStatuses.IsOpen(Status);

    private Negotiation() { }

    public Negotiation(string code, long clientId, long propertyId, long offerId, long brokerId, long? leadId, NegotiationType type,
        decimal? targetAmount, string? notes, DateTime now)
    {
        Code = code;
        ClientId = clientId;
        PropertyId = propertyId;
        OfferId = offerId;
        LeadId = leadId;
        Type = type;
        Status = NegotiationStatus.Aberta;
        OpenedAt = now;
        Update(targetAmount, notes, brokerId);
    }

    /// <summary>Compra/Venda pedem oferta de venda; Locação pede oferta de locação.</summary>
    public static bool TypeMatchesOffer(NegotiationType type, Properties.OfferPurpose purpose) =>
        type == NegotiationType.Locacao ? purpose == Properties.OfferPurpose.Locacao : purpose == Properties.OfferPurpose.Venda;

    public void Update(decimal? targetAmount, string? notes, long brokerId)
    {
        EnsureOpen();
        if (targetAmount is <= 0) throw Rule("negotiations.amount_positive", "O valor pretendido deve ser maior que zero.");
        if (targetAmount is { } t && decimal.Round(t, 2) != t) throw Rule("negotiations.amount_precision", "Use no máximo 2 casas decimais.");
        TargetAmount = targetAmount;
        Notes = Clean(notes, 2000);
        BrokerId = brokerId;
    }

    public static bool CanTransition(NegotiationStatus from, NegotiationStatus to) => (from, to) switch
    {
        _ when from == to || !NegotiationStatuses.IsOpen(from) => false,
        (NegotiationStatus.Aberta, NegotiationStatus.EmAndamento) => true,
        (NegotiationStatus.Proposta, NegotiationStatus.EmAndamento) => true,
        (_, NegotiationStatus.Perdida or NegotiationStatus.Cancelada) => true,
        _ => false,
    };

    /// <summary>Andamento, perda (com motivo) ou cancelamento. Encerrar cancela as propostas em aberto.</summary>
    public void ChangeStatus(NegotiationStatus to, string? reason, DateTime now, long? userId)
    {
        if (to == NegotiationStatus.Ganha)
            throw Rule("negotiations.win_requires_conversion", "Para ganhar a negociação, converta a proposta aceita em venda ou contrato.");
        if (!CanTransition(Status, to)) throw Rule("negotiations.invalid_status_transition", $"Não é possível passar a negociação de {Status} para {to}.");
        var text = Clean(reason, 500);
        if (to == NegotiationStatus.Perdida && text is null) throw Rule("negotiations.lost_reason_required", "Informe o motivo da perda.");

        Status = to;
        if (!NegotiationStatuses.IsOpen(to))
        {
            ClosedAt = now;
            LostReason = to == NegotiationStatus.Perdida ? text : null;
            foreach (var p in _proposals.Where(p => p.IsOpen))
                p.Transition(ProposalStatus.Cancelada, null, "Negociação encerrada", now, userId);
        }
    }

    /// <summary>Conclui a negociação a partir da proposta aceita (conversão em venda).</summary>
    public Proposal Win(DateTime now)
    {
        EnsureOpen();
        var accepted = _proposals.SingleOrDefault(p => p.Status == ProposalStatus.Aceita)
                       ?? throw Rule("negotiations.no_accepted_proposal", "A conversão exige uma proposta aceita.");
        Status = NegotiationStatus.Ganha;
        ClosedAt = now;
        ClosedAmount = accepted.Amount;
        LostReason = null;
        return accepted;
    }

    /// <summary>Encerra como perdida porque o imóvel foi negociado em outra negociação.</summary>
    public void LoseBecauseOfferClosed(string reason, DateTime now, long? userId) =>
        ChangeStatus(NegotiationStatus.Perdida, reason, now, userId);

    // ---------------- Propostas ----------------

    public Proposal AddProposal(decimal amount, string? conditions, PaymentMethod method, DateOnly validUntil, bool send,
        DateOnly today, DateTime now, long? userId)
    {
        EnsureOpen();
        if (validUntil < today) throw Rule("proposals.validity_past", "A validade da proposta não pode estar no passado.");
        var proposal = new Proposal(amount, conditions, method, validUntil);
        proposal.Record(null, ProposalStatus.Rascunho, amount, null, now, userId);
        _proposals.Add(proposal);
        if (send) proposal.Transition(ProposalStatus.Enviada, null, null, now, userId);
        if (Status is NegotiationStatus.Aberta or NegotiationStatus.EmAndamento) Status = NegotiationStatus.Proposta;
        return proposal;
    }

    public void UpdateProposal(long proposalId, decimal amount, string? conditions, PaymentMethod method, DateOnly validUntil, DateOnly today)
    {
        EnsureOpen();
        if (validUntil < today) throw Rule("proposals.validity_past", "A validade da proposta não pode estar no passado.");
        FindProposal(proposalId).Edit(amount, conditions, method, validUntil);
    }

    /// <summary>
    /// Altera a situação de uma proposta. Aceitar exige validade vigente e recusa as demais em aberto.
    /// Retorna as outras propostas afetadas.
    /// </summary>
    public IReadOnlyList<Proposal> ChangeProposalStatus(long proposalId, ProposalStatus to, decimal? amount, string? comment,
        DateOnly today, DateTime now, long? userId)
    {
        EnsureOpen();
        ExpireProposals(today, now, userId);
        var proposal = FindProposal(proposalId);
        if (proposal.Status == ProposalStatus.Expirada)
            throw Rule("proposals.expired", "A proposta está vencida. Registre uma nova proposta.");
        if (to == ProposalStatus.Expirada) throw Rule("proposals.invalid_status_transition", "A expiração é automática.");
        proposal.Transition(to, amount, comment, now, userId);

        var affected = new List<Proposal>();
        if (to == ProposalStatus.Aceita)
            foreach (var other in _proposals.Where(p => p != proposal && p.IsOpen))
            {
                other.Transition(ProposalStatus.Recusada, null, "Outra proposta foi aceita", now, userId);
                affected.Add(other);
            }
        SyncStatusWithProposals();
        return affected;
    }

    /// <summary>Consolida como Expirada as propostas em aberto com validade vencida (derivado na leitura).</summary>
    public int ExpireProposals(DateOnly today, DateTime now, long? userId)
    {
        var expired = _proposals.Where(p => p.IsOpen && p.ValidUntil < today).ToList();
        foreach (var p in expired) p.Transition(ProposalStatus.Expirada, null, "Validade vencida", now, userId);
        SyncStatusWithProposals();
        return expired.Count;
    }

    /// <summary>Sem proposta em aberto nem aceita, a negociação volta de Proposta para Em andamento.</summary>
    private void SyncStatusWithProposals()
    {
        if (Status == NegotiationStatus.Proposta && !_proposals.Any(p => p.IsOpen || p.Status == ProposalStatus.Aceita))
            Status = NegotiationStatus.EmAndamento;
    }

    public Proposal FindProposal(long id) =>
        _proposals.SingleOrDefault(p => p.Id == id) ?? throw Rule("proposals.not_found", "Proposta não encontrada nesta negociação.");

    private void EnsureOpen()
    {
        if (!IsOpen) throw Rule("negotiations.closed", "A negociação está encerrada.");
    }

    internal static BusinessRuleException Rule(string code, string message) => new(code, message);
    internal static string? Clean(string? v, int max) => string.IsNullOrWhiteSpace(v) ? null : v.Trim()[..Math.Min(v.Trim().Length, max)];
}

public class Proposal : Entity, IAuditable, IVersioned
{
    private readonly List<ProposalEvent> _events = [];

    public long NegotiationId { get; private set; }
    public decimal Amount { get; private set; }
    public string? Conditions { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; }
    public DateOnly ValidUntil { get; private set; }
    public ProposalStatus Status { get; private set; }

    public IReadOnlyCollection<ProposalEvent> Events => _events;

    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    public bool IsOpen => ProposalStatuses.IsOpen(Status);

    /// <summary>Situação exibida: proposta em aberto com validade vencida aparece como Expirada antes de ser consolidada.</summary>
    public ProposalStatus EffectiveStatus(DateOnly today) => IsOpen && ValidUntil < today ? ProposalStatus.Expirada : Status;

    private Proposal() { }

    internal Proposal(decimal amount, string? conditions, PaymentMethod method, DateOnly validUntil)
    {
        Status = ProposalStatus.Rascunho;
        SetValues(amount, conditions, method, validUntil);
    }

    internal void Edit(decimal amount, string? conditions, PaymentMethod method, DateOnly validUntil)
    {
        if (Status != ProposalStatus.Rascunho)
            throw Negotiation.Rule("proposals.not_draft", "Somente rascunhos podem ser editados; registre contraproposta ou nova proposta.");
        SetValues(amount, conditions, method, validUntil);
    }

    public static bool CanTransition(ProposalStatus from, ProposalStatus to) => (from, to) switch
    {
        _ when from == to || !ProposalStatuses.IsOpen(from) => false,
        (_, ProposalStatus.Expirada or ProposalStatus.Cancelada) => true,
        (ProposalStatus.Rascunho, ProposalStatus.Enviada) => true,
        (ProposalStatus.Enviada, ProposalStatus.ContraProposta or ProposalStatus.Aceita or ProposalStatus.Recusada) => true,
        (ProposalStatus.ContraProposta, ProposalStatus.Enviada or ProposalStatus.Aceita or ProposalStatus.Recusada) => true,
        _ => false,
    };

    /// <summary>Transição com histórico. Contraproposta e reenvio podem trazer novo valor.</summary>
    internal void Transition(ProposalStatus to, decimal? amount, string? comment, DateTime now, long? userId)
    {
        if (!CanTransition(Status, to)) throw Negotiation.Rule("proposals.invalid_status_transition", $"Não é possível passar a proposta de {Status} para {to}.");
        if (amount is not null && to is not (ProposalStatus.ContraProposta or ProposalStatus.Enviada))
            throw Negotiation.Rule("proposals.amount_not_allowed", "Novo valor só pode ser informado em contraproposta ou reenvio.");
        if (amount is { } a) SetValues(a, Conditions, PaymentMethod, ValidUntil);
        var from = Status;
        Status = to;
        Record(from, to, amount, comment, now, userId);
    }

    internal void Record(ProposalStatus? from, ProposalStatus to, decimal? amount, string? comment, DateTime now, long? userId) =>
        _events.Add(new ProposalEvent(from, to, amount, Negotiation.Clean(comment, 500), now, userId));

    private void SetValues(decimal amount, string? conditions, PaymentMethod method, DateOnly validUntil)
    {
        if (amount <= 0) throw Negotiation.Rule("proposals.amount_positive", "O valor da proposta deve ser maior que zero.");
        if (decimal.Round(amount, 2) != amount) throw Negotiation.Rule("proposals.amount_precision", "Use no máximo 2 casas decimais.");
        Amount = amount;
        Conditions = Negotiation.Clean(conditions, 2000);
        PaymentMethod = method;
        ValidUntil = validUntil;
    }
}

/// <summary>Histórico de situações da proposta (somente inclusão).</summary>
public class ProposalEvent : Entity
{
    public long ProposalId { get; private set; }
    public ProposalStatus? FromStatus { get; private set; }
    public ProposalStatus ToStatus { get; private set; }
    public decimal? Amount { get; private set; }
    public string? Comment { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public long? CreatedById { get; private set; }

    private ProposalEvent() { }

    internal ProposalEvent(ProposalStatus? from, ProposalStatus to, decimal? amount, string? comment, DateTime now, long? userId)
    {
        FromStatus = from;
        ToStatus = to;
        Amount = amount;
        Comment = comment;
        CreatedAt = now;
        CreatedById = userId;
    }
}
