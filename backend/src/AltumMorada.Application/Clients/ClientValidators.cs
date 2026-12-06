using AltumMorada.Application.Common;
using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Common;
using FluentValidation;

namespace AltumMorada.Application.Clients;

public sealed class ClientRequestValidator : AbstractValidator<ClientRequest>
{
    public ClientRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Informe o nome.").MaximumLength(150);
        RuleFor(x => x.TradeName).MaximumLength(150);
        RuleFor(x => x.Document).Must((r, doc) => BrazilianDocument.IsValid(r.PersonType, doc))
            .When(x => !string.IsNullOrWhiteSpace(x.Document))
            .WithMessage(r => r.PersonType == PersonType.Fisica ? "CPF inválido." : "CNPJ inválido.");
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Contacts).Must(c => c is null || c.Count <= 20).WithMessage("Máximo de 20 contatos.");
        RuleForEach(x => x.Contacts).ChildRules(c =>
        {
            c.RuleFor(x => x.Value).NotEmpty().WithMessage("Informe o contato.").MaximumLength(200);
            c.RuleFor(x => x.Value).EmailAddress().When(x => x.Type == ContactType.Email).WithMessage("E-mail inválido.");
            c.RuleFor(x => x.Value).Must(v => ClientContact.NormalizePhone(v).Length is >= 10 and <= 11)
                .When(x => x.Type != ContactType.Email).WithMessage("Telefone deve ter DDD + número (10 ou 11 dígitos).");
            c.RuleFor(x => x.Label).MaximumLength(50);
        });
        RuleFor(x => x.Addresses).Must(a => a is null || a.Count <= 5).WithMessage("Máximo de 5 endereços.");
        RuleForEach(x => x.Addresses).ChildRules(a => a.RuleFor(x => x.Address).NotNull().SetValidator(new AddressValidator()));
        RuleFor(x => x.Interests).Must(i => i is null || i.Count <= 10).WithMessage("Máximo de 10 interesses.");
        RuleForEach(x => x.Interests).ChildRules(i =>
        {
            i.RuleFor(x => x.PriceMin).GreaterThanOrEqualTo(0).When(x => x.PriceMin is not null);
            i.RuleFor(x => x.PriceMax).GreaterThanOrEqualTo(x => x.PriceMin ?? 0).When(x => x.PriceMax is not null)
                .WithMessage("O preço máximo deve ser maior ou igual ao mínimo.");
            i.RuleFor(x => x.BedroomsMin).InclusiveBetween(0, 20).When(x => x.BedroomsMin is not null);
            i.RuleFor(x => x.ParkingMin).InclusiveBetween(0, 20).When(x => x.ParkingMin is not null);
            i.RuleFor(x => x.Notes).MaximumLength(500);
        });
    }
}
