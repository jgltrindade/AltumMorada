using AltumMorada.API.Auth;
using AltumMorada.Application.Common;
using AltumMorada.Application.Properties;
using AltumMorada.Domain.Security;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace AltumMorada.API.Controllers;

[ApiController]
[Route("api/properties")]
public sealed class PropertiesController(PropertyService properties, PropertyOfferService offers, PropertyImageService images) : ControllerBase
{
    /// <summary>Limite de transporte do upload; o limite efetivo por imagem vem de SystemSettings (uploads.limits).</summary>
    private const long UploadRequestLimit = 52L * 1024 * 1024;

    [HttpGet]
    [RequirePermission(Permissions.PropertiesRead)]
    public Task<PagedResult<PropertyListItem>> List([FromQuery] PropertyListQuery query, CancellationToken ct) => properties.ListAsync(query, ct);

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.PropertiesRead)]
    public Task<PropertyDetail> Get(long id, CancellationToken ct) => properties.GetAsync(id, ct);

    [HttpPost]
    [RequirePermission(Permissions.PropertiesWrite)]
    public async Task<ActionResult<PropertyDetail>> Create(PropertyRequest request, CancellationToken ct)
    {
        var result = await properties.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [HttpPut("{id:long}")]
    [RequirePermission(Permissions.PropertiesWrite)]
    public Task<PropertyDetail> Update(long id, PropertyRequest request, CancellationToken ct) => properties.UpdateAsync(id, request, ct);

    [HttpPost("{id:long}/status")]
    [RequirePermission(Permissions.PropertiesWrite)]
    public Task<PropertyDetail> ChangeStatus(long id, PropertyStatusRequest request, CancellationToken ct) => properties.ChangeStatusAsync(id, request, ct);

    [HttpPut("{id:long}/owners")]
    [RequirePermission(Permissions.PropertiesWrite)]
    [RequirePermission(Permissions.OwnersWrite)]
    public Task<PropertyDetail> SetOwners(long id, PropertyOwnersRequest request, CancellationToken ct) => properties.SetOwnersAsync(id, request, ct);

    [HttpPut("{id:long}/brokers")]
    [RequirePermission(Permissions.PropertiesWrite)]
    [RequirePermission(Permissions.RecordsAll)]
    public Task<PropertyDetail> SetBrokers(long id, PropertyBrokersRequest request, CancellationToken ct) => properties.SetBrokersAsync(id, request, ct);

    // ---------------- Ofertas ----------------

    [HttpPost("{id:long}/offers")]
    [RequirePermission(Permissions.OffersWrite)]
    public Task<PropertyOfferDto> CreateOffer(long id, OfferRequest request, CancellationToken ct) => offers.CreateAsync(id, request, ct);

    [HttpPut("{id:long}/offers/{offerId:long}")]
    [RequirePermission(Permissions.OffersWrite)]
    public Task<PropertyOfferDto> UpdateOffer(long id, long offerId, OfferRequest request, CancellationToken ct) =>
        offers.UpdateAsync(id, offerId, request, ct);

    [HttpPost("{id:long}/offers/{offerId:long}/status")]
    [RequirePermission(Permissions.OffersWrite)]
    public Task<PropertyOfferDto> ChangeOfferStatus(long id, long offerId, OfferStatusRequest request, CancellationToken ct) =>
        offers.ChangeStatusAsync(id, offerId, request, ct);

    // ---------------- Galeria ----------------

    /// <summary>Envia uma imagem (multipart, campo "file"; legenda opcional em "caption").</summary>
    [HttpPost("{id:long}/images")]
    [RequirePermission(Permissions.PropertyImagesWrite)]
    [RequestSizeLimit(UploadRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadRequestLimit)]
    public async Task<PropertyImageDto> Upload(long id, IFormFile? file, [FromForm] string? caption, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new ValidationException([new ValidationFailure("File", "Selecione uma imagem.")]);
        await using var stream = file.OpenReadStream();
        return await images.UploadAsync(id, stream, file.FileName, caption, ct);
    }

    [HttpGet("{id:long}/images/{imageId:long}/content")]
    [RequirePermission(Permissions.PropertiesRead)]
    public async Task<IActionResult> ImageContent(long id, long imageId, CancellationToken ct)
    {
        var image = await images.OpenAsync(id, imageId, ct);
        Response.Headers[HeaderNames.CacheControl] = "private, max-age=86400";
        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        Response.Headers[HeaderNames.ContentSecurityPolicy] = "default-src 'none'";
        return File(image.Content, image.ContentType, enableRangeProcessing: false);
    }

    [HttpDelete("{id:long}/images/{imageId:long}")]
    [RequirePermission(Permissions.PropertyImagesWrite)]
    public async Task<IActionResult> DeleteImage(long id, long imageId, CancellationToken ct)
    {
        await images.DeleteAsync(id, imageId, ct);
        return NoContent();
    }

    [HttpPost("{id:long}/images/{imageId:long}/main")]
    [RequirePermission(Permissions.PropertyImagesWrite)]
    public Task<IReadOnlyList<PropertyImageDto>> SetMainImage(long id, long imageId, CancellationToken ct) => images.SetMainAsync(id, imageId, ct);

    [HttpPut("{id:long}/images/order")]
    [RequirePermission(Permissions.PropertyImagesWrite)]
    public Task<IReadOnlyList<PropertyImageDto>> ReorderImages(long id, ImageOrderRequest request, CancellationToken ct) => images.ReorderAsync(id, request, ct);

    [HttpPut("{id:long}/images/{imageId:long}/caption")]
    [RequirePermission(Permissions.PropertyImagesWrite)]
    public Task<PropertyImageDto> UpdateCaption(long id, long imageId, ImageCaptionRequest request, CancellationToken ct) =>
        images.UpdateCaptionAsync(id, imageId, request, ct);
}

[ApiController]
[Route("api")]
public sealed class LookupsController(LookupService lookups) : ControllerBase
{
    [HttpGet("features")]
    [RequirePermission(Permissions.PropertiesRead)]
    public Task<IReadOnlyList<FeatureRef>> Features(CancellationToken ct) => lookups.FeaturesAsync(ct);

    [HttpGet("brokers")]
    [RequirePermission(Permissions.PropertiesRead)]
    public Task<IReadOnlyList<BrokerItem>> Brokers(CancellationToken ct) => lookups.BrokersAsync(ct);
}
