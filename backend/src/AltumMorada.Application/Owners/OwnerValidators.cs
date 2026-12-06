using AltumMorada.Application.Common;
using AltumMorada.Domain.Common;
using FluentValidation;

namespace AltumMorada.Application.Owners;

public sealed class OwnerRequestValidator : AbstractValidator<OwnerRequest>
{
    public OwnerRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Informe o nome.").MaximumLength(150);
        RuleFor(x => x.TradeName).MaximumLength(150);
        RuleFor(x => x.Document).NotEmpty().WithMessage("Informe o CPF/CNPJ.")
            .Must((r, doc) => BrazilianDocument.IsValid(r.PersonType, doc))
            .WithMessage(r => r.PersonType == PersonType.Fisica ? "CPF inválido." : "CNPJ inválido.");
        RuleFor(x => x.StateRegistration).MaximumLength(30);
        RuleFor(x => x.Email).MaximumLength(200).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email)).WithMessage("E-mail inválido.");
        RuleFor(x => x.Phone).MaximumLength(30);
        RuleFor(x => x.WhatsApp).MaximumLength(30);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Address!).SetValidator(new AddressValidator()).When(x => x.Address is not null);
        When(x => x.Bank is not null, () =>
        {
            RuleFor(x => x.Bank!.BankName).MaximumLength(100);
            RuleFor(x => x.Bank!.BankBranch).MaximumLength(20);
            RuleFor(x => x.Bank!.BankAccount).MaximumLength(30);
            RuleFor(x => x.Bank!.BankAccountType).MaximumLength(30);
            RuleFor(x => x.Bank!.PixKey).MaximumLength(120);
        });
    }
}
