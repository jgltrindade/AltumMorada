using AltumMorada.Domain.Common;
using FluentValidation;

namespace AltumMorada.Application.Common;

public sealed class AddressValidator : AbstractValidator<AddressDto>
{
    public AddressValidator()
    {
        RuleFor(x => x.Street).MaximumLength(150);
        RuleFor(x => x.Number).MaximumLength(20);
        RuleFor(x => x.Complement).MaximumLength(100);
        RuleFor(x => x.District).MaximumLength(100);
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.State).Must(s => string.IsNullOrWhiteSpace(s) || Address.States.Contains(s.Trim().ToUpperInvariant()))
            .WithMessage("UF inválida.");
        RuleFor(x => x.ZipCode).Must(z => string.IsNullOrWhiteSpace(z) || BrazilianDocument.OnlyDigits(z).Length == 8)
            .WithMessage("CEP deve ter 8 dígitos.");
    }
}
