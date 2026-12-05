using FluentValidation;

namespace AltumMorada.Application.Users;

internal static class UserFieldRules
{
    public static readonly string[] States =
    [
        "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA", "MT", "MS", "MG", "PA",
        "PB", "PR", "PE", "PI", "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO",
    ];
}

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Informe o nome.").MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().WithMessage("Informe o e-mail.").EmailAddress().WithMessage("E-mail inválido.").MaximumLength(200);
        RuleFor(x => x.Phone).MaximumLength(30);
        RuleFor(x => x.Creci).MaximumLength(20);
        RuleFor(x => x.CreciState).Must(s => s is null || UserFieldRules.States.Contains(s.ToUpperInvariant()))
            .WithMessage("UF do CRECI inválida.");
        RuleFor(x => x.JobTitle).MaximumLength(100);
        RuleFor(x => x.RoleIds).NotEmpty().WithMessage("Selecione ao menos um perfil.");
    }
}

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Informe o nome.").MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().WithMessage("Informe o e-mail.").EmailAddress().WithMessage("E-mail inválido.").MaximumLength(200);
        RuleFor(x => x.Phone).MaximumLength(30);
        RuleFor(x => x.Creci).MaximumLength(20);
        RuleFor(x => x.CreciState).Must(s => s is null || UserFieldRules.States.Contains(s.ToUpperInvariant()))
            .WithMessage("UF do CRECI inválida.");
        RuleFor(x => x.JobTitle).MaximumLength(100);
        RuleFor(x => x.RoleIds).NotEmpty().WithMessage("Selecione ao menos um perfil.");
    }
}
