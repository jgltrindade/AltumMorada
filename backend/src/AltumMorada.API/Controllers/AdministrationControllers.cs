using AltumMorada.API.Auth;
using AltumMorada.Application.Audit;
using AltumMorada.Application.Common;
using AltumMorada.Application.Settings;
using AltumMorada.Domain.Security;
using Microsoft.AspNetCore.Mvc;

namespace AltumMorada.API.Controllers;

[ApiController]
[Route("api/audit")]
public sealed class AuditController(AuditQueryService audit) : ControllerBase
{
    [HttpGet]
    [RequirePermission(Permissions.AuditRead)]
    public Task<PagedResult<AuditListItem>> List([FromQuery] AuditQuery query, CancellationToken ct) => audit.ListAsync(query, ct);

    [HttpGet("options")]
    [RequirePermission(Permissions.AuditRead)]
    public Task<AuditFilterOptions> Options(CancellationToken ct) => audit.OptionsAsync(ct);

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.AuditRead)]
    public Task<AuditDetail> Get(long id, CancellationToken ct) => audit.GetAsync(id, ct);
}

[ApiController]
[Route("api/settings")]
public sealed class SettingsController(SettingsService settings) : ControllerBase
{
    /// <summary>
    /// Dados institucionais (nome, CNPJ, CRECI, contato) para cabeçalhos de impressos. Exige apenas usuário autenticado
    /// (política padrão): não há dado pessoal nem configuração sensível nesta seção.
    /// </summary>
    [HttpGet("company")]
    public Task<CompanyProfile> Company(CancellationToken ct) => settings.CompanyAsync(ct);

    [HttpGet]
    [RequirePermission(Permissions.SettingsManage)]
    public Task<SettingsDto> Get(CancellationToken ct) => settings.GetAsync(ct);

    [HttpPut("company")]
    [RequirePermission(Permissions.SettingsManage)]
    public Task<SettingsDto> UpdateCompany(CompanyProfileRequest request, CancellationToken ct) => settings.UpdateCompanyAsync(request, ct);

    [HttpPut("presence")]
    [RequirePermission(Permissions.SettingsManage)]
    public Task<SettingsDto> UpdatePresence(PresenceSettingsRequest request, CancellationToken ct) => settings.UpdatePresenceAsync(request, ct);

    [HttpPut("rentals")]
    [RequirePermission(Permissions.SettingsManage)]
    public Task<SettingsDto> UpdateRentals(RentalDefaultsRequest request, CancellationToken ct) => settings.UpdateRentalsAsync(request, ct);

    [HttpPut("uploads")]
    [RequirePermission(Permissions.SettingsManage)]
    public Task<SettingsDto> UpdateUploads(UploadLimitsRequest request, CancellationToken ct) => settings.UpdateUploadsAsync(request, ct);
}
