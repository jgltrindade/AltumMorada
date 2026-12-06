using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Rentals;

/// <summary>Índice de reajuste configurável (IPCA, IGP-M…). Não guarda percentuais: cada reajuste informa o seu.</summary>
public class AdjustmentIndex : Entity
{
    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }

    private AdjustmentIndex() { }

    public AdjustmentIndex(string code, string name, string? description)
    {
        Code = code;
        Name = name;
        Description = description;
        IsActive = true;
    }
}

/// <summary>Condições financeiras e de vigência do contrato (editáveis apenas em elaboração).</summary>
public sealed record ContractTerms(
    DateOnly StartDate,
    DateOnly EndDate,
    decimal InitialRent,
    int DueDay,
    long AdjustmentIndexId,
    int AdjustmentPeriodMonths,
    decimal LateFeePercent,
    decimal InterestPercentMonthly,
    decimal AdminFeePercent,
    bool ProRata,
    bool TenantPaysCondo,
    bool TenantPaysIptu,
    decimal? CondoAmount,
    decimal? IptuMonthlyAmount,
    string? Notes);

/// <summary>Parte do contrato informada na tela (locador com participação; locatário/fiador/procurador sem).</summary>
public sealed record ContractPartyInput(ContractPartyRole Role, long? ClientId, long? OwnerId, decimal? SharePercent, bool IsPrimary);

/// <summary>
/// Contrato de locação (docs/business-rules.md §6.1). Partes e garantias pertencem ao agregado; trocas de partes
/// encerram a linha anterior (EndDate) e criam outra, preservando o histórico.
/// </summary>
public class RentalContract : Entity, IAuditable, IVersioned
{
    public const decimal FullShare = 100.0000m;

    private readonly List<RentalContractParty> _parties = [];
    private readonly List<RentalGuarantee> _guarantees = [];

    public string Code { get; private set; } = null!;
    public long PropertyId { get; private set; }
    public long? OfferId { get; private set; }
    public long? NegotiationId { get; private set; }
    public long BrokerId { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public decimal InitialRent { get; private set; }
    public decimal CurrentRent { get; private set; }
    public int DueDay { get; private set; }
    public long AdjustmentIndexId { get; private set; }
    public int AdjustmentPeriodMonths { get; private set; }
    public DateOnly NextAdjustmentDate { get; private set; }
    public decimal LateFeePercent { get; private set; }
    public decimal InterestPercentMonthly { get; private set; }
    public decimal AdminFeePercent { get; private set; }
    public bool ProRata { get; private set; }
    public bool TenantPaysCondo { get; private set; }
    public bool TenantPaysIptu { get; private set; }
    public decimal? CondoAmount { get; private set; }
    public decimal? IptuMonthlyAmount { get; private set; }
    public ContractStatus Status { get; private set; }
    public DateOnly? SignedAt { get; private set; }
    public DateTime? ActivatedAt { get; private set; }
    public DateOnly? TerminatedAt { get; private set; }
    public string? TerminationReason { get; private set; }
    public string? Notes { get; private set; }

    public IReadOnlyCollection<RentalContractParty> Parties => _parties;
    public IReadOnlyCollection<RentalGuarantee> Guarantees => _guarantees;

    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    private RentalContract() { }

    public RentalContract(string code, long propertyId, long? offerId, long? negotiationId, long brokerId, ContractTerms terms)
    {
        Code = code;
        PropertyId = propertyId;
        OfferId = offerId;
        NegotiationId = negotiationId;
        BrokerId = brokerId;
        Status = ContractStatus.EmElaboracao;
        ApplyTerms(terms);
    }

    public IEnumerable<RentalContractParty> CurrentParties => _parties.Where(p => p.EndDate is null);
    public IEnumerable<RentalContractParty> Landlords => CurrentParties.Where(p => p.Role == ContractPartyRole.Locador);
    public IEnumerable<RentalContractParty> Tenants => CurrentParties.Where(p => p.Role == ContractPartyRole.Locatario);

    /// <summary>Último dia em que o contrato produz efeitos (data de término ou de encerramento antecipado).</summary>
    public DateOnly EffectiveEndDate => TerminatedAt is { } t && t < EndDate ? t : EndDate;

    public bool Covers(DateOnly from, DateOnly to) => StartDate <= to && EffectiveEndDate >= from;

    // ---------------- Termos ----------------

    public void UpdateTerms(long brokerId, ContractTerms terms)
    {
        EnsureStatus("contracts.not_editable", "Somente contratos em elaboração podem ter as condições alteradas.", ContractStatus.EmElaboracao);
        BrokerId = brokerId;
        ApplyTerms(terms);
    }

    private void ApplyTerms(ContractTerms t)
    {
        if (t.EndDate <= t.StartDate) throw Rule("contracts.invalid_period", "O término deve ser posterior ao início.");
        if (t.InitialRent <= 0 || decimal.Round(t.InitialRent, 2) != t.InitialRent)
            throw Rule("contracts.invalid_rent", "Informe um aluguel maior que zero, com até 2 casas decimais.");
        if (t.DueDay is < 1 or > 28) throw Rule("contracts.invalid_due_day", "O dia de vencimento deve estar entre 1 e 28.");
        if (t.AdjustmentPeriodMonths is < 1 or > 120) throw Rule("contracts.invalid_adjustment_period", "A periodicidade do reajuste deve estar entre 1 e 120 meses.");
        if (t.LateFeePercent is < 0 or > 100 || t.InterestPercentMonthly is < 0 or > 100 || t.AdminFeePercent is < 0 or > 100)
            throw Rule("contracts.invalid_percent", "Multa, juros e taxa de administração devem estar entre 0 e 100%.");
        if (t.CondoAmount is < 0 || t.IptuMonthlyAmount is < 0) throw Rule("contracts.invalid_amount", "Condomínio e IPTU não podem ser negativos.");

        StartDate = t.StartDate;
        EndDate = t.EndDate;
        InitialRent = t.InitialRent;
        CurrentRent = t.InitialRent;
        DueDay = t.DueDay;
        AdjustmentIndexId = t.AdjustmentIndexId;
        AdjustmentPeriodMonths = t.AdjustmentPeriodMonths;
        NextAdjustmentDate = t.StartDate.AddMonths(t.AdjustmentPeriodMonths);
        LateFeePercent = t.LateFeePercent;
        InterestPercentMonthly = t.InterestPercentMonthly;
        AdminFeePercent = t.AdminFeePercent;
        ProRata = t.ProRata;
        TenantPaysCondo = t.TenantPaysCondo;
        TenantPaysIptu = t.TenantPaysIptu;
        CondoAmount = t.TenantPaysCondo ? t.CondoAmount : null;
        IptuMonthlyAmount = t.TenantPaysIptu ? t.IptuMonthlyAmount : null;
        Notes = string.IsNullOrWhiteSpace(t.Notes) ? null : t.Notes.Trim();
    }

    // ---------------- Partes ----------------

    /// <summary>
    /// Define as partes vigentes. Em elaboração, a lista é substituída; depois, partes removidas ou alteradas recebem
    /// <c>EndDate</c> e novas linhas são criadas (histórico). Locadores precisam somar exatamente 100%.
    /// </summary>
    public void SetParties(IReadOnlyCollection<ContractPartyInput> parties, DateOnly today)
    {
        if (ContractStatuses.IsTerminated(Status)) throw Rule("contracts.terminated", "Contrato encerrado não pode ser alterado.");
        foreach (var p in parties)
        {
            if ((p.ClientId is null) == (p.OwnerId is null))
                throw Rule("contracts.party_reference", "Cada parte deve referenciar um cliente ou um proprietário.");
            if (p.Role == ContractPartyRole.Locador)
            {
                if (p.OwnerId is null) throw Rule("contracts.landlord_owner", "O locador deve ser um proprietário cadastrado.");
                if (p.SharePercent is not { } s || s <= 0 || s > FullShare || decimal.Round(s, 4) != s)
                    throw Rule("contracts.landlord_share", "Informe a participação do locador (maior que 0, até 100, 4 casas).");
            }
            else
            {
                if (p.ClientId is null) throw Rule("contracts.party_client", "Locatário, fiador e procurador devem ser clientes cadastrados.");
                if (p.SharePercent is not null) throw Rule("contracts.share_landlord_only", "Somente locadores têm participação.");
            }
        }
        if (parties.GroupBy(p => (p.Role, p.ClientId, p.OwnerId)).Any(g => g.Count() > 1))
            throw Rule("contracts.party_duplicated", "A mesma pessoa foi informada mais de uma vez no mesmo papel.");
        var landlords = parties.Where(p => p.Role == ContractPartyRole.Locador).ToList();
        if (landlords.Count > 0 && landlords.Sum(p => p.SharePercent!.Value) != FullShare)
            throw Rule("contracts.share_sum", "A soma das participações dos locadores deve ser exatamente 100%.");
        if (Status != ContractStatus.EmElaboracao)
        {
            if (landlords.Count == 0) throw Rule("contracts.landlord_required", "Informe ao menos um locador.");
            if (!parties.Any(p => p.Role == ContractPartyRole.Locatario)) throw Rule("contracts.tenant_required", "Informe ao menos um locatário.");
        }

        var normalized = parties.Select(p => p with { IsPrimary = p.IsPrimary }).ToList();
        // Principal: um por papel (o primeiro marcado ou, sem marcação, o primeiro informado).
        foreach (var role in normalized.Select(p => p.Role).Distinct().ToList())
        {
            var ofRole = normalized.Where(p => p.Role == role).ToList();
            var primary = ofRole.FirstOrDefault(p => p.IsPrimary) ?? ofRole[0];
            foreach (var p in ofRole) normalized[normalized.IndexOf(p)] = p with { IsPrimary = ReferenceEquals(p, primary) };
        }

        if (Status == ContractStatus.EmElaboracao)
        {
            _parties.Clear();
            foreach (var p in normalized) _parties.Add(new RentalContractParty(p, StartDate));
            return;
        }
        foreach (var current in CurrentParties.ToList())
        {
            var match = normalized.FirstOrDefault(p => p.Role == current.Role && p.ClientId == current.ClientId && p.OwnerId == current.OwnerId);
            if (match is null || match.SharePercent != current.SharePercent || match.IsPrimary != current.IsPrimary) current.End(today);
        }
        foreach (var p in normalized.Where(p => !CurrentParties.Any(c => c.Role == p.Role && c.ClientId == p.ClientId && c.OwnerId == p.OwnerId)))
            _parties.Add(new RentalContractParty(p, today));
    }

    // ---------------- Garantias ----------------

    public RentalGuarantee AddGuarantee(GuaranteeType type, decimal? amount, long? guarantorClientId, string? insurer, string? policyNumber,
        DateOnly validFrom, DateOnly? validTo, string? notes)
    {
        if (ContractStatuses.IsTerminated(Status)) throw Rule("contracts.terminated", "Contrato encerrado não pode ser alterado.");
        var guarantee = new RentalGuarantee(type, amount, guarantorClientId, insurer, policyNumber, validFrom, validTo, notes);
        if (type == GuaranteeType.SemGarantia && _guarantees.Any(g => g.Status == GuaranteeStatus.Vigente && g.Type != GuaranteeType.SemGarantia))
            throw Rule("guarantees.conflict", "Há garantia vigente: cancele-a antes de registrar contrato sem garantia.");
        if (type != GuaranteeType.SemGarantia)
            foreach (var g in _guarantees.Where(g => g.Status == GuaranteeStatus.Vigente && g.Type == GuaranteeType.SemGarantia))
                g.ChangeStatus(GuaranteeStatus.Cancelada);
        _guarantees.Add(guarantee);
        return guarantee;
    }

    public void ChangeGuaranteeStatus(long guaranteeId, GuaranteeStatus status)
    {
        var g = _guarantees.SingleOrDefault(x => x.Id == guaranteeId) ?? throw Rule("guarantees.not_found", "Garantia não encontrada neste contrato.");
        g.ChangeStatus(status);
    }

    public bool HasValidGuarantee => _guarantees.Any(g => g.Status == GuaranteeStatus.Vigente);

    // ---------------- Situação ----------------

    /// <summary>Envia para assinatura: exige partes e garantia completas (o serviço verifica sobreposição sob bloqueio do imóvel).</summary>
    public void SendForSignature()
    {
        EnsureStatus("contracts.invalid_transition", "Somente contratos em elaboração podem ser enviados para assinatura.", ContractStatus.EmElaboracao);
        EnsureComplete();
        Status = ContractStatus.AguardandoAssinatura;
    }

    public void BackToDraft()
    {
        EnsureStatus("contracts.invalid_transition", "Somente contratos aguardando assinatura voltam para elaboração.", ContractStatus.AguardandoAssinatura);
        Status = ContractStatus.EmElaboracao;
    }

    public void Activate(DateOnly signedAt, DateTime now)
    {
        EnsureStatus("contracts.invalid_transition", "Somente contratos aguardando assinatura podem ser ativados.", ContractStatus.AguardandoAssinatura);
        EnsureComplete();
        if (signedAt > EndDate) throw Rule("contracts.invalid_signature_date", "A data de assinatura não pode ser posterior ao término.");
        SignedAt = signedAt;
        ActivatedAt = now;
        Status = ContractStatus.Ativo;
    }

    public void Suspend()
    {
        EnsureStatus("contracts.invalid_transition", "Somente contratos ativos podem ser suspensos.", ContractStatus.Ativo);
        Status = ContractStatus.Suspenso;
    }

    public void Resume()
    {
        EnsureStatus("contracts.invalid_transition", "Somente contratos suspensos podem ser reativados.", ContractStatus.Suspenso);
        Status = ContractStatus.Ativo;
    }

    /// <summary>Encerra (fim natural) ou rescinde (antecipado). Data e motivo obrigatórios.</summary>
    public void Terminate(ContractStatus kind, DateOnly date, string reason)
    {
        if (kind is not (ContractStatus.Encerrado or ContractStatus.Rescindido))
            throw Rule("contracts.invalid_transition", "Informe Encerrado ou Rescindido.");
        EnsureStatus("contracts.invalid_transition", "Somente contratos ativos ou suspensos podem ser encerrados.", ContractStatus.Ativo, ContractStatus.Suspenso);
        if (string.IsNullOrWhiteSpace(reason)) throw Rule("contracts.termination_reason", "Informe o motivo do encerramento.");
        if (date < StartDate) throw Rule("contracts.invalid_termination_date", "A data de encerramento não pode ser anterior ao início.");
        Status = kind;
        TerminatedAt = date;
        TerminationReason = reason.Trim();
    }

    /// <summary>Aplica reajuste aprovado: novo aluguel vale para as próximas cobranças; a próxima data avança um período.</summary>
    public void ApplyAdjustment(decimal previousRent, decimal newRent)
    {
        EnsureStatus("adjustments.contract_not_active", "Reajuste só pode ser aplicado em contrato ativo ou suspenso.", ContractStatus.Ativo, ContractStatus.Suspenso);
        if (CurrentRent != previousRent)
            throw Rule("adjustments.stale", "O aluguel do contrato mudou desde a proposta: registre um novo reajuste.");
        CurrentRent = newRent;
        NextAdjustmentDate = NextAdjustmentDate.AddMonths(AdjustmentPeriodMonths);
    }

    private void EnsureComplete()
    {
        var landlords = Landlords.ToList();
        if (landlords.Count == 0) throw Rule("contracts.landlord_required", "Informe ao menos um locador.");
        if (landlords.Sum(l => l.SharePercent ?? 0) != FullShare)
            throw Rule("contracts.share_sum", "A soma das participações dos locadores deve ser exatamente 100%.");
        if (!Tenants.Any()) throw Rule("contracts.tenant_required", "Informe ao menos um locatário.");
        if (!HasValidGuarantee)
            throw Rule("contracts.guarantee_required", "Registre uma garantia vigente ou marque o contrato como sem garantia.");
    }

    private void EnsureStatus(string code, string message, params ContractStatus[] allowed)
    {
        if (!allowed.Contains(Status)) throw Rule(code, message);
    }

    internal static BusinessRuleException Rule(string code, string message) => new(code, message);
}

public class RentalContractParty : Entity
{
    public long ContractId { get; private set; }
    public ContractPartyRole Role { get; private set; }
    public long? ClientId { get; private set; }
    public long? OwnerId { get; private set; }
    public decimal? SharePercent { get; private set; }
    public bool IsPrimary { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }

    private RentalContractParty() { }

    internal RentalContractParty(ContractPartyInput input, DateOnly startDate)
    {
        Role = input.Role;
        ClientId = input.ClientId;
        OwnerId = input.OwnerId;
        SharePercent = input.SharePercent;
        IsPrimary = input.IsPrimary;
        StartDate = startDate;
    }

    internal void End(DateOnly date) => EndDate ??= date < StartDate ? StartDate : date;
}

public class RentalGuarantee : Entity, IAuditable
{
    public long ContractId { get; private set; }
    public GuaranteeType Type { get; private set; }
    public decimal? Amount { get; private set; }
    public long? GuarantorClientId { get; private set; }
    public string? Insurer { get; private set; }
    public string? PolicyNumber { get; private set; }
    public DateOnly ValidFrom { get; private set; }
    public DateOnly? ValidTo { get; private set; }
    public GuaranteeStatus Status { get; private set; }
    public string? Notes { get; private set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    private RentalGuarantee() { }

    internal RentalGuarantee(GuaranteeType type, decimal? amount, long? guarantorClientId, string? insurer, string? policyNumber,
        DateOnly validFrom, DateOnly? validTo, string? notes)
    {
        if (amount is <= 0) throw RentalContract.Rule("guarantees.invalid_amount", "O valor da garantia deve ser maior que zero.");
        if (validTo is { } to && to < validFrom) throw RentalContract.Rule("guarantees.invalid_period", "A vigência final não pode ser anterior à inicial.");
        switch (type)
        {
            case GuaranteeType.Caucao when amount is null:
                throw RentalContract.Rule("guarantees.amount_required", "Informe o valor da caução.");
            case GuaranteeType.Fiador when guarantorClientId is null:
                throw RentalContract.Rule("guarantees.guarantor_required", "Informe o fiador (cliente cadastrado).");
            case GuaranteeType.SeguroFianca or GuaranteeType.TituloCapitalizacao when string.IsNullOrWhiteSpace(insurer) || validTo is null:
                throw RentalContract.Rule("guarantees.policy_required", "Informe a seguradora/emissor e a vigência final.");
        }
        Type = type;
        Amount = type == GuaranteeType.SemGarantia ? null : amount;
        GuarantorClientId = type == GuaranteeType.Fiador ? guarantorClientId : null;
        Insurer = string.IsNullOrWhiteSpace(insurer) ? null : insurer.Trim();
        PolicyNumber = string.IsNullOrWhiteSpace(policyNumber) ? null : policyNumber.Trim();
        ValidFrom = validFrom;
        ValidTo = validTo;
        Status = GuaranteeStatus.Vigente;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    internal void ChangeStatus(GuaranteeStatus status)
    {
        if (Status != GuaranteeStatus.Vigente) throw RentalContract.Rule("guarantees.closed", "Somente garantias vigentes podem mudar de situação.");
        if (status == GuaranteeStatus.Vigente) return;
        Status = status;
    }

    /// <summary>Seguro-fiança/título com vencimento em até 30 dias (alerta).</summary>
    public bool ExpiresSoon(DateOnly today) => Status == GuaranteeStatus.Vigente && ValidTo is { } to && to <= today.AddDays(30);
}
