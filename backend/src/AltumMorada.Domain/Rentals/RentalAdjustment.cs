using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Rentals;

/// <summary>
/// Reajuste de aluguel (docs/business-rules.md §6.4): proposta com fonte obrigatória → aprovação por outro usuário →
/// aplicação no contrato. O sistema não busca nem inventa percentuais.
/// </summary>
public class RentalAdjustment : Entity, IVersioned
{
    public long ContractId { get; private set; }
    public long AdjustmentIndexId { get; private set; }
    public DateOnly BaseDate { get; private set; }
    public string ReferencePeriod { get; private set; } = null!;
    public decimal Percent { get; private set; }
    public string Source { get; private set; } = null!;
    public decimal PreviousRent { get; private set; }
    public decimal NewRent { get; private set; }
    public DateOnly EffectiveCompetence { get; private set; }
    public AdjustmentStatus Status { get; private set; }
    public long ProposedById { get; private set; }
    public DateTime ProposedAt { get; private set; }
    public long? ApprovedById { get; private set; }
    public DateTime? ApprovedAt { get; private set; }
    public DateTime? AppliedAt { get; private set; }
    public long? DecidedById { get; private set; }
    public string? RejectionReason { get; private set; }
    public int Version { get; set; }

    private RentalAdjustment() { }

    public RentalAdjustment(long contractId, long indexId, DateOnly baseDate, string referencePeriod, decimal percent, string source,
        decimal previousRent, DateOnly effectiveCompetence, bool confirmNegative, long proposedById, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(source)) throw Rule("adjustments.source_required", "Informe a fonte oficial do índice e a data da consulta.");
        if (string.IsNullOrWhiteSpace(referencePeriod)) throw Rule("adjustments.period_required", "Informe o período de referência do índice.");
        if (percent is <= -100 or > 100 || decimal.Round(percent, 6) != percent)
            throw Rule("adjustments.invalid_percent", "Percentual inválido (entre -100 e 100, até 6 casas decimais).");
        if (percent < 0 && !confirmNegative)
            throw Rule("adjustments.negative_confirmation", "Percentual negativo (deflação) exige confirmação explícita.");
        ContractId = contractId;
        AdjustmentIndexId = indexId;
        BaseDate = baseDate;
        ReferencePeriod = referencePeriod.Trim();
        Percent = percent;
        Source = source.Trim();
        PreviousRent = previousRent;
        NewRent = RentalCalculator.AdjustedRent(previousRent, percent);
        if (NewRent <= 0) throw Rule("adjustments.invalid_rent", "O novo aluguel deve ser maior que zero.");
        EffectiveCompetence = RentalCalculator.MonthStart(effectiveCompetence);
        Status = AdjustmentStatus.Proposto;
        ProposedById = proposedById;
        ProposedAt = now;
    }

    public bool IsPending => Status is AdjustmentStatus.Proposto or AdjustmentStatus.Aprovado;

    /// <summary>Aprovação por usuário diferente do proponente (D10).</summary>
    public void Approve(long userId, DateTime now)
    {
        if (Status != AdjustmentStatus.Proposto) throw Rule("adjustments.invalid_transition", "Somente reajustes propostos podem ser aprovados.");
        if (userId == ProposedById) throw Rule("adjustments.same_user", "O reajuste deve ser aprovado por um usuário diferente de quem o propôs.");
        Status = AdjustmentStatus.Aprovado;
        ApprovedById = userId;
        ApprovedAt = now;
        DecidedById = userId;
    }

    public void Reject(long userId, string reason, DateTime now)
    {
        if (Status != AdjustmentStatus.Proposto) throw Rule("adjustments.invalid_transition", "Somente reajustes propostos podem ser rejeitados.");
        if (string.IsNullOrWhiteSpace(reason)) throw Rule("adjustments.rejection_reason", "Informe o motivo da rejeição.");
        Status = AdjustmentStatus.Rejeitado;
        RejectionReason = reason.Trim();
        DecidedById = userId;
        ApprovedAt = now;
    }

    public void Cancel(long userId, string? reason)
    {
        if (!IsPending) throw Rule("adjustments.invalid_transition", "Somente reajustes propostos ou aprovados podem ser cancelados.");
        Status = AdjustmentStatus.Cancelado;
        RejectionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        DecidedById = userId;
    }

    /// <summary>
    /// Aplica no contrato (aluguel atual e próxima data). Só a partir da competência de vigência: aplicar antes faria
    /// as cobranças de meses anteriores saírem com o aluguel novo. Cobranças já geradas não mudam.
    /// </summary>
    public void Apply(RentalContract contract, DateOnly today, DateTime now)
    {
        if (Status != AdjustmentStatus.Aprovado) throw Rule("adjustments.invalid_transition", "Somente reajustes aprovados podem ser aplicados.");
        if (contract.Id != ContractId) throw new InvalidOperationException("Contrato do reajuste não confere.");
        if (RentalCalculator.MonthStart(today) < EffectiveCompetence)
            throw Rule("adjustments.not_yet_effective",
                $"O reajuste vigora a partir da competência {EffectiveCompetence:MM/yyyy}: aplique-o a partir desse mês.");
        contract.ApplyAdjustment(PreviousRent, NewRent);
        Status = AdjustmentStatus.Aplicado;
        AppliedAt = now;
    }

    private static BusinessRuleException Rule(string code, string message) => new(code, message);
}
