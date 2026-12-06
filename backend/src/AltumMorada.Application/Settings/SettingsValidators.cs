using AltumMorada.Domain.Common;
using AltumMorada.Domain.Properties;
using FluentValidation;

namespace AltumMorada.Application.Settings;

public sealed class CompanyProfileRequestValidator : AbstractValidator<CompanyProfileRequest>
{
    public CompanyProfileRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Informe o nome da empresa.").MaximumLength(150);
        RuleFor(x => x.LegalName).MaximumLength(200);
        RuleFor(x => x.Cnpj).Must(c => string.IsNullOrWhiteSpace(c) || BrazilianDocument.IsValidCnpj(BrazilianDocument.OnlyDigits(c)))
            .WithMessage("CNPJ inválido.");
        RuleFor(x => x.Creci).MaximumLength(30);
        RuleFor(x => x.Phone).MaximumLength(30);
        RuleFor(x => x.Email).EmailAddress().WithMessage("E-mail inválido.").MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Address).MaximumLength(300);
    }
}

public sealed class PresenceSettingsRequestValidator : AbstractValidator<PresenceSettingsRequest>
{
    public PresenceSettingsRequestValidator()
    {
        RuleFor(x => x.ValidityHours).InclusiveBetween(1, 24).WithMessage("A validade da presença deve ficar entre 1 e 24 horas.");
        RuleFor(x => x.QrTtlMinutes).InclusiveBetween(1, 60).WithMessage("A validade do QR Code deve ficar entre 1 e 60 minutos.");
        RuleFor(x => x.PublicBaseUrl)
            .MaximumLength(200)
            .Must(u => Uri.TryCreate(u!.Trim(), UriKind.Absolute, out var parsed) && parsed.Scheme is "http" or "https"
                && string.IsNullOrEmpty(parsed.Query) && string.IsNullOrEmpty(parsed.Fragment))
            .WithMessage("Informe uma URL http(s) completa, sem parâmetros (ex.: https://192.168.0.10).")
            .When(x => !string.IsNullOrWhiteSpace(x.PublicBaseUrl));
    }
}

public sealed class RentalDefaultsRequestValidator : AbstractValidator<RentalDefaultsRequest>
{
    public RentalDefaultsRequestValidator()
    {
        RuleFor(x => x.LateFeePercent).InclusiveBetween(0, 100).Must(v => decimal.Round(v, 6) == v)
            .WithMessage("A multa deve ficar entre 0% e 100%, com até 6 casas decimais.");
        RuleFor(x => x.InterestPercentMonthly).InclusiveBetween(0, 100).Must(v => decimal.Round(v, 6) == v)
            .WithMessage("Os juros devem ficar entre 0% e 100% ao mês, com até 6 casas decimais.");
    }
}

/// <summary>Teto de 24 MB: o Nginx aceita corpos de até 25 MB (client_max_body_size), já contando o envelope multipart.</summary>
public sealed class UploadLimitsRequestValidator : AbstractValidator<UploadLimitsRequest>
{
    public const int MaxUploadMb = 24;

    public UploadLimitsRequestValidator()
    {
        RuleFor(x => x.MaxImageMb).InclusiveBetween(1, MaxUploadMb).WithMessage($"O limite por imagem deve ficar entre 1 e {MaxUploadMb} MB.");
        RuleFor(x => x.MaxDocumentMb).InclusiveBetween(1, MaxUploadMb).WithMessage($"O limite por documento deve ficar entre 1 e {MaxUploadMb} MB.");
        RuleFor(x => x.MaxImagesPerProperty).InclusiveBetween(1, Property.MaxImages)
            .WithMessage($"O limite de imagens por imóvel deve ficar entre 1 e {Property.MaxImages}.");
    }
}
