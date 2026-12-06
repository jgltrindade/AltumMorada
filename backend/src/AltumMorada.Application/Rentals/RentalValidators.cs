using AltumMorada.Domain.Rentals;
using FluentValidation;

namespace AltumMorada.Application.Rentals;

internal static class MoneyRules
{
    public static bool TwoDecimals(decimal v) => decimal.Round(v, 2) == v;
    public static bool TwoDecimals(decimal? v) => v is null || decimal.Round(v.Value, 2) == v.Value;
    public static bool SixDecimals(decimal? v) => v is null || decimal.Round(v.Value, 6) == v.Value;
}

public sealed class ContractPartyRequestValidator : AbstractValidator<ContractPartyRequest>
{
    public ContractPartyRequestValidator()
    {
        RuleFor(x => x.Role).IsInEnum();
        RuleFor(x => x.SharePercent).InclusiveBetween(0.0001m, 100m).When(x => x.SharePercent is not null)
            .WithMessage("A participação deve estar entre 0,0001 e 100.");
    }
}

public sealed class ContractRequestValidator : AbstractValidator<ContractRequest>
{
    public ContractRequestValidator()
    {
        RuleFor(x => x.PropertyId).GreaterThan(0).WithMessage("Informe o imóvel.");
        RuleFor(x => x.EndDate).GreaterThan(x => x.StartDate).WithMessage("O término deve ser posterior ao início.");
        RuleFor(x => x.InitialRent).GreaterThan(0).Must(MoneyRules.TwoDecimals).WithMessage("Informe um aluguel maior que zero, com até 2 casas.");
        RuleFor(x => x.DueDay).InclusiveBetween(1, 28).WithMessage("O dia de vencimento deve estar entre 1 e 28.");
        RuleFor(x => x.AdjustmentIndexId).GreaterThan(0).WithMessage("Informe o índice de reajuste.");
        RuleFor(x => x.AdjustmentPeriodMonths).InclusiveBetween(1, 120).WithMessage("A periodicidade deve estar entre 1 e 120 meses.");
        RuleFor(x => x.LateFeePercent).InclusiveBetween(0, 100).Must(MoneyRules.SixDecimals).When(x => x.LateFeePercent is not null);
        RuleFor(x => x.InterestPercentMonthly).InclusiveBetween(0, 100).Must(MoneyRules.SixDecimals).When(x => x.InterestPercentMonthly is not null);
        RuleFor(x => x.AdminFeePercent).InclusiveBetween(0, 100).Must(v => MoneyRules.SixDecimals(v))
            .WithMessage("A taxa de administração deve estar entre 0 e 100%.");
        RuleFor(x => x.CondoAmount).GreaterThan(0).Must(MoneyRules.TwoDecimals).When(x => x.TenantPaysCondo && x.CondoAmount is not null)
            .WithMessage("Informe o valor do condomínio (maior que zero).");
        RuleFor(x => x.IptuMonthlyAmount).GreaterThan(0).Must(MoneyRules.TwoDecimals).When(x => x.TenantPaysIptu && x.IptuMonthlyAmount is not null)
            .WithMessage("Informe o valor mensal do IPTU (maior que zero).");
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleForEach(x => x.Parties).SetValidator(new ContractPartyRequestValidator());
    }
}

public sealed class GuaranteeRequestValidator : AbstractValidator<GuaranteeRequest>
{
    public GuaranteeRequestValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Amount).GreaterThan(0).Must(MoneyRules.TwoDecimals).When(x => x.Amount is not null).WithMessage("Valor inválido.");
        RuleFor(x => x.Insurer).MaximumLength(150);
        RuleFor(x => x.PolicyNumber).MaximumLength(60);
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.ValidTo).GreaterThanOrEqualTo(x => x.ValidFrom).When(x => x.ValidTo is not null)
            .WithMessage("A vigência final não pode ser anterior à inicial.");
    }
}

public sealed class ContractTerminateRequestValidator : AbstractValidator<ContractTerminateRequest>
{
    public ContractTerminateRequestValidator()
    {
        RuleFor(x => x.Kind).Must(k => k is ContractStatus.Encerrado or ContractStatus.Rescindido).WithMessage("Informe Encerrado ou Rescindido.");
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Informe o motivo.").MaximumLength(500);
    }
}

public sealed class OccurrenceRequestValidator : AbstractValidator<OccurrenceRequest>
{
    public OccurrenceRequestValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Description).NotEmpty().WithMessage("Descreva a ocorrência.").MaximumLength(2000);
    }
}

public sealed class OccurrenceCloseRequestValidator : AbstractValidator<OccurrenceCloseRequest>
{
    public OccurrenceCloseRequestValidator()
    {
        RuleFor(x => x.Status).Must(s => s is OccurrenceStatus.Resolvida or OccurrenceStatus.Cancelada).WithMessage("Informe Resolvida ou Cancelada.");
        RuleFor(x => x.Resolution).MaximumLength(1000);
    }
}

public sealed class ChargeGenerateRequestValidator : AbstractValidator<ChargeGenerateRequest>
{
    public ChargeGenerateRequestValidator()
    {
        RuleForEach(x => x.Extras).ChildRules(e =>
        {
            e.RuleFor(x => x.Type).Must(t => t is ChargeItemType.TaxaExtra or ChargeItemType.Desconto)
                .WithMessage("Na geração, só é possível acrescentar taxa extra ou desconto.");
            e.RuleFor(x => x.Description).NotEmpty().WithMessage("Informe a descrição do item.").MaximumLength(200);
            e.RuleFor(x => x.Amount).NotEqual(0).Must(MoneyRules.TwoDecimals).WithMessage("Valor inválido.");
        });
    }
}

public sealed class ChargeItemRequestValidator : AbstractValidator<ChargeItemRequest>
{
    public ChargeItemRequestValidator()
    {
        RuleFor(x => x.Type).Must(t => t is ChargeItemType.TaxaExtra or ChargeItemType.Desconto or ChargeItemType.Ajuste
                                        or ChargeItemType.Condominio or ChargeItemType.Iptu)
            .WithMessage("Tipo de item não permitido.");
        RuleFor(x => x.Description).NotEmpty().WithMessage("Informe a descrição do item.").MaximumLength(200);
        RuleFor(x => x.Amount).NotEqual(0).Must(MoneyRules.TwoDecimals).WithMessage("Valor inválido.");
    }
}

public sealed class ChargeCancelRequestValidator : AbstractValidator<ChargeCancelRequest>
{
    public ChargeCancelRequestValidator() => RuleFor(x => x.Reason).NotEmpty().WithMessage("Informe o motivo do cancelamento.").MaximumLength(500);
}

public sealed class PaymentRequestValidator : AbstractValidator<PaymentRequest>
{
    public PaymentRequestValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).Must(MoneyRules.TwoDecimals).WithMessage("Informe um valor maior que zero, com até 2 casas.");
        RuleFor(x => x.Method).IsInEnum();
        RuleFor(x => x.Reference).MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(64).Matches("^[A-Za-z0-9-]+$").WithMessage("Chave de idempotência inválida.");
        RuleFor(x => x.WaiverReason).NotEmpty().When(x => x.WaiveLateCharges).WithMessage("Informe o motivo da dispensa.").MaximumLength(500);
    }
}

public sealed class PaymentReverseRequestValidator : AbstractValidator<PaymentReverseRequest>
{
    public PaymentReverseRequestValidator() => RuleFor(x => x.Reason).NotEmpty().WithMessage("Informe o motivo do estorno.").MaximumLength(500);
}

public sealed class AdjustmentProposeRequestValidator : AbstractValidator<AdjustmentProposeRequest>
{
    public AdjustmentProposeRequestValidator()
    {
        RuleFor(x => x.ContractId).GreaterThan(0);
        RuleFor(x => x.ReferencePeriod).NotEmpty().WithMessage("Informe o período de referência.").MaximumLength(60);
        RuleFor(x => x.Source).NotEmpty().WithMessage("Informe a fonte oficial e a data da consulta.").MaximumLength(500);
        RuleFor(x => x.Percent).GreaterThan(-100).LessThanOrEqualTo(100).Must(p => MoneyRules.SixDecimals(p))
            .WithMessage("Percentual inválido (entre -100 e 100, até 6 casas).");
    }
}

public sealed class DeductionRequestValidator : AbstractValidator<DeductionRequest>
{
    public DeductionRequestValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Description).NotEmpty().WithMessage("Informe a descrição.").MaximumLength(200);
        RuleFor(x => x.Amount).GreaterThan(0).Must(MoneyRules.TwoDecimals).WithMessage("Informe um valor maior que zero, com até 2 casas.");
    }
}

public sealed class TransferPaidRequestValidator : AbstractValidator<TransferPaidRequest>
{
    public TransferPaidRequestValidator() => RuleFor(x => x.Reference).NotEmpty().WithMessage("Informe a referência do pagamento.").MaximumLength(100);
}

public sealed class MaintenanceRequestInputValidator : AbstractValidator<MaintenanceRequestInput>
{
    public MaintenanceRequestInputValidator()
    {
        RuleFor(x => x.PropertyId).GreaterThan(0).WithMessage("Informe o imóvel.");
        RuleFor(x => x.RequestedByType).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.RequesterName).NotEmpty().WithMessage("Informe o solicitante.").MaximumLength(150);
        RuleFor(x => x.Title).NotEmpty().WithMessage("Informe o título.").MaximumLength(150);
        RuleFor(x => x.Description).NotEmpty().WithMessage("Descreva o problema.").MaximumLength(2000);
    }
}

public sealed class MaintenanceStatusRequestValidator : AbstractValidator<MaintenanceStatusRequest>
{
    public MaintenanceStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Comment).MaximumLength(500);
        RuleFor(x => x.CostAmount).GreaterThanOrEqualTo(0).Must(MoneyRules.TwoDecimals).When(x => x.CostAmount is not null).WithMessage("Custo inválido.");
    }
}
