using AltumMorada.Application.Common;
using FluentValidation;

namespace AltumMorada.Application.Properties;

public sealed class PropertyRequestValidator : AbstractValidator<PropertyRequest>
{
    public PropertyRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().WithMessage("Informe o título.").MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(5000);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Address).NotNull().WithMessage("Informe o endereço.").SetValidator(new AddressValidator()!);
        RuleFor(x => x.Address!.Street).NotEmpty().WithMessage("Informe o logradouro.").When(x => x.Address is not null);
        RuleFor(x => x.Address!.City).NotEmpty().WithMessage("Informe a cidade.").When(x => x.Address is not null);
        RuleFor(x => x.Address!.State).NotEmpty().WithMessage("Informe a UF.").When(x => x.Address is not null);
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90).When(x => x.Latitude is not null);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180).When(x => x.Longitude is not null);
        RuleFor(x => x.Latitude).NotNull().When(x => x.Longitude is not null).WithMessage("Informe latitude e longitude juntas.");
        RuleFor(x => x.Longitude).NotNull().When(x => x.Latitude is not null).WithMessage("Informe latitude e longitude juntas.");
        RuleFor(x => x.TotalArea).InclusiveBetween(0, 99_999_999.99m).PrecisionScale(10, 2, true).When(x => x.TotalArea is not null);
        RuleFor(x => x.PrivateArea).InclusiveBetween(0, 99_999_999.99m).PrecisionScale(10, 2, true).When(x => x.PrivateArea is not null);
        RuleFor(x => x.Bedrooms).InclusiveBetween(0, 99);
        RuleFor(x => x.Suites).InclusiveBetween(0, 99).LessThanOrEqualTo(x => x.Bedrooms).WithMessage("Suítes não podem exceder os quartos.");
        RuleFor(x => x.Bathrooms).InclusiveBetween(0, 99);
        RuleFor(x => x.ParkingSpaces).InclusiveBetween(0, 99);
        RuleFor(x => x.Floor).InclusiveBetween(-10, 300).When(x => x.Floor is not null);
        RuleFor(x => x.CondoFeeReference).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true).When(x => x.CondoFeeReference is not null);
        RuleFor(x => x.IptuAnnualReference).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true).When(x => x.IptuAnnualReference is not null);
        RuleFor(x => x.FeatureIds).Must(f => f is null || f.Count <= 100).WithMessage("Características demais.");
    }
}

public sealed class OfferRequestValidator : AbstractValidator<OfferRequest>
{
    public OfferRequestValidator()
    {
        RuleFor(x => x.Price).GreaterThan(0).WithMessage("O preço deve ser maior que zero.")
            .PrecisionScale(18, 2, true).WithMessage("O preço aceita no máximo 2 casas decimais.");
        RuleFor(x => x.Conditions).MaximumLength(2000);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate!.Value)
            .When(x => x.EndDate is not null && x.StartDate is not null).WithMessage("A data final não pode ser anterior à inicial.");
    }
}

public sealed class PropertyOwnersRequestValidator : AbstractValidator<PropertyOwnersRequest>
{
    public PropertyOwnersRequestValidator()
    {
        RuleFor(x => x.Owners).NotNull().Must(o => o.Count <= 20).WithMessage("Máximo de 20 proprietários.");
        RuleForEach(x => x.Owners).ChildRules(o =>
        {
            o.RuleFor(x => x.SharePercent).GreaterThan(0).LessThanOrEqualTo(100).PrecisionScale(7, 4, true)
                .When(x => x.SharePercent is not null).WithMessage("Percentual entre 0 e 100, com até 4 casas decimais.");
        });
    }
}
