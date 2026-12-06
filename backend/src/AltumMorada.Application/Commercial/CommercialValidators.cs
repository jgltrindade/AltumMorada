using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Commercial;
using FluentValidation;

namespace AltumMorada.Application.Commercial;

public sealed class LeadRequestValidator : AbstractValidator<LeadRequest>
{
    public LeadRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Informe o nome do lead.").MaximumLength(150);
        RuleFor(x => x.Phone).MaximumLength(30)
            .Must(p => ClientContact.NormalizePhone(p!).Length is >= 10 and <= 11).When(x => !string.IsNullOrWhiteSpace(x.Phone))
            .WithMessage("Telefone deve ter DDD + número (10 ou 11 dígitos).");
        RuleFor(x => x.Email).MaximumLength(200).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email)).WithMessage("E-mail inválido.");
        RuleFor(x => x).Must(x => !string.IsNullOrWhiteSpace(x.Phone) || !string.IsNullOrWhiteSpace(x.Email))
            .WithName("Phone").WithMessage("Informe telefone ou e-mail do lead.");
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.Interest).IsInEnum();
        RuleFor(x => x.DesiredRegion).MaximumLength(200);
        RuleFor(x => x.PriceMin).GreaterThanOrEqualTo(0).When(x => x.PriceMin is not null);
        RuleFor(x => x.PriceMax).GreaterThanOrEqualTo(x => x.PriceMin ?? 0).When(x => x.PriceMax is not null)
            .WithMessage("O preço máximo deve ser maior ou igual ao mínimo.");
        RuleFor(x => x.Notes).MaximumLength(LeadNote.MaxLength);
    }
}

public sealed class LeadNoteRequestValidator : AbstractValidator<LeadNoteRequest>
{
    public LeadNoteRequestValidator()
    {
        RuleFor(x => x.Kind).Must(k => k is LeadNoteKind.Nota or LeadNoteKind.Ligacao or LeadNoteKind.Mensagem)
            .WithMessage("Tipo de registro inválido.");
        RuleFor(x => x.Content).NotEmpty().WithMessage("Escreva o conteúdo da nota.").MaximumLength(LeadNote.MaxLength);
    }
}

public sealed class NegotiationRequestValidator : AbstractValidator<NegotiationRequest>
{
    public NegotiationRequestValidator()
    {
        RuleFor(x => x.ClientId).GreaterThan(0).WithMessage("Informe o cliente.");
        RuleFor(x => x.OfferId).GreaterThan(0).WithMessage("Informe a oferta do imóvel.");
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.TargetAmount).GreaterThan(0).When(x => x.TargetAmount is not null).WithMessage("O valor pretendido deve ser maior que zero.");
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class ProposalRequestValidator : AbstractValidator<ProposalRequest>
{
    public ProposalRequestValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("O valor da proposta deve ser maior que zero.");
        RuleFor(x => x.PaymentMethod).IsInEnum();
        RuleFor(x => x.ValidUntil).NotEmpty().WithMessage("Informe a validade da proposta.");
        RuleFor(x => x.Conditions).MaximumLength(2000);
    }
}

public sealed class VisitRequestValidator : AbstractValidator<VisitRequest>
{
    public VisitRequestValidator()
    {
        RuleFor(x => x.PropertyId).GreaterThan(0).WithMessage("Informe o imóvel.");
        RuleFor(x => x.ClientId).GreaterThan(0).WithMessage("Informe o cliente.");
        RuleFor(x => x.ScheduledEnd).GreaterThan(x => x.ScheduledStart).WithMessage("O término deve ser posterior ao início.");
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}
