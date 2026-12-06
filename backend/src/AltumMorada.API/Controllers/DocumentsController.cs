using AltumMorada.API.Auth;
using AltumMorada.Application.Documents;
using AltumMorada.Domain.Documents;
using AltumMorada.Domain.Security;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace AltumMorada.API.Controllers;

/// <summary>
/// Documentos anexados a registros. O download só passa por aqui (o Nginx não serve o storage), sempre como anexo e com
/// cabeçalhos que impedem a interpretação do conteúdo pelo navegador.
/// </summary>
[ApiController]
[Route("api/documents")]
public sealed class DocumentsController(DocumentService documents) : ControllerBase
{
    // Limite de transporte; o limite efetivo vem de SystemSettings["uploads.limits"] (máx. 100 MB).
    private const long UploadRequestLimit = 101L * 1024 * 1024;

    [HttpGet]
    [RequirePermission(Permissions.DocumentsRead)]
    public Task<IReadOnlyList<DocumentDto>> List([FromQuery] DocumentTarget target, [FromQuery] long targetId, CancellationToken ct) =>
        documents.ListAsync(target, targetId, ct);

    /// <summary>Multipart: "file", "target", "targetId", "category" e "title" (opcional; padrão = nome do arquivo).</summary>
    [HttpPost]
    [RequirePermission(Permissions.DocumentsWrite)]
    [RequestSizeLimit(UploadRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadRequestLimit)]
    public async Task<ActionResult<DocumentDto>> Upload(IFormFile? file, [FromForm] DocumentTarget target, [FromForm] long targetId,
        [FromForm] DocumentCategory category, [FromForm] string? title, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new ValidationException([new ValidationFailure("File", "Selecione um arquivo.")]);
        if (targetId <= 0) throw new ValidationException([new ValidationFailure("TargetId", "Informe o registro do documento.")]);
        await using var stream = file.OpenReadStream();
        var result = await documents.UploadAsync(target, targetId, title, category, stream, file.FileName, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("{id:long}/content")]
    [RequirePermission(Permissions.DocumentsRead)]
    public async Task<IActionResult> Content(long id, CancellationToken ct)
    {
        var document = await documents.OpenAsync(id, ct);
        Response.Headers[HeaderNames.CacheControl] = "private, no-store";
        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        Response.Headers[HeaderNames.ContentSecurityPolicy] = "default-src 'none'; sandbox";
        // fileDownloadName gera Content-Disposition: attachment (com filename* em UTF-8).
        return File(document.Content, document.ContentType, document.FileName, enableRangeProcessing: false);
    }

    [HttpDelete("{id:long}")]
    [RequirePermission(Permissions.DocumentsWrite)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await documents.DeleteAsync(id, ct);
        return NoContent();
    }
}
