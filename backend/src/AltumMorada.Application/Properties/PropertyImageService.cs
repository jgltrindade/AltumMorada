using System.Security.Cryptography;
using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Properties;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AltumMorada.Application.Properties;

/// <summary>
/// Galeria do imóvel. Upload de um arquivo por requisição: tamanho limitado (SystemSettings), formato identificado pela
/// assinatura binária (JPEG/PNG/WebP) e coerente com a extensão, nome físico gerado e download somente pela API.
/// Toda alteração da galeria ocorre em transação com a linha do imóvel bloqueada (FOR UPDATE): limite de quantidade,
/// duplicidade por SHA-256 e unicidade da imagem principal são verificados sem corrida entre requisições simultâneas.
/// </summary>
public sealed class PropertyImageService(
    IAppDbContext db,
    IAuditLogger audit,
    ICurrentUser currentUser,
    DataScope scope,
    PropertyService properties,
    IFileStorage storage,
    TimeProvider clock,
    ILogger<PropertyImageService> logger)
{
    public async Task<PropertyImageDto> UploadAsync(long propertyId, Stream content, string fileName, string? caption, CancellationToken ct)
    {
        var limits = await UploadLimits.LoadAsync(db, ct);
        using var buffer = new MemoryStream();
        if (!await CopyLimitedAsync(content, buffer, limits.MaxImageBytes, ct))
            throw Invalid($"A imagem excede o limite de {limits.MaxImageMb} MB.");
        if (buffer.Length == 0) throw Invalid("O arquivo está vazio.");

        var bytes = buffer.GetBuffer().AsSpan(0, (int)buffer.Length);
        var info = ImageInspector.Inspect(bytes) ?? throw Invalid("Formato não suportado. Envie imagens JPG, PNG ou WebP.");
        if (!ImageInspector.ExtensionMatches(fileName, info)) throw Invalid("A extensão do arquivo não corresponde ao seu conteúdo.");
        var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await properties.LockAsync(propertyId, ct);
        var property = await properties.LoadAsync(propertyId, tracking: true, ct);
        if (property.Images.Count >= limits.MaxImagesPerProperty)
            throw new BusinessRuleException("properties.images_limit", $"O imóvel já tem o máximo de {limits.MaxImagesPerProperty} imagens.");
        if (property.Images.Any(i => i.Sha256 == sha))
            throw new BusinessRuleException("properties.image_duplicate", "Esta imagem já está na galeria do imóvel.");

        buffer.Position = 0;
        var key = await storage.SaveAsync(buffer, info.Extension, ct);
        try
        {
            var image = property.AddImage(new StoredImage(key, SafeFileName(fileName, info.Extension), info.ContentType, buffer.Length, sha,
                info.Width, info.Height), caption);
            image.CreatedAt = clock.UtcNow();
            image.CreatedById = currentUser.UserId;
            audit.Log(AuditActions.ImageAdded, nameof(Property), property.Id.ToString(), $"Imagem adicionada ao imóvel {property.Code}",
                new { image.OriginalFileName, image.ContentType, image.SizeBytes, image.Width, image.Height });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ToDto(image);
        }
        catch
        {
            // Sem o registro confirmado, o arquivo recém-gravado não pode ficar órfão.
            await storage.DeleteAsync(key, CancellationToken.None);
            throw;
        }
    }

    public async Task DeleteAsync(long propertyId, long imageId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await properties.LockAsync(propertyId, ct);
        var property = await properties.LoadAsync(propertyId, tracking: true, ct);
        var image = property.Images.FirstOrDefault(i => i.Id == imageId);
        var key = property.RemoveImage(imageId);
        audit.Log(AuditActions.ImageRemoved, nameof(Property), property.Id.ToString(), $"Imagem removida do imóvel {property.Code}",
            new { image?.OriginalFileName });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        // Somente após o commit; falha aqui deixa apenas um arquivo sem referência (não afeta dados), registrada em log.
        try { await storage.DeleteAsync(key, CancellationToken.None); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Arquivo da imagem {ImageId} do imóvel {PropertyId} não foi removido do storage ({StorageKey})", imageId, propertyId, key);
        }
    }

    public async Task<IReadOnlyList<PropertyImageDto>> SetMainAsync(long propertyId, long imageId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await properties.LockAsync(propertyId, ct);
        var property = await properties.LoadAsync(propertyId, tracking: true, ct);
        property.SetMainImage(imageId);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return List(property);
    }

    public async Task<IReadOnlyList<PropertyImageDto>> ReorderAsync(long propertyId, ImageOrderRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await properties.LockAsync(propertyId, ct);
        var property = await properties.LoadAsync(propertyId, tracking: true, ct);
        property.ReorderImages(request.ImageIds ?? []);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return List(property);
    }

    public async Task<PropertyImageDto> UpdateCaptionAsync(long propertyId, long imageId, ImageCaptionRequest request, CancellationToken ct)
    {
        if (request.Caption is { Length: > 200 }) throw new ValidationException([new ValidationFailure("Caption", "Máximo de 200 caracteres.")]);
        var property = await properties.LoadAsync(propertyId, tracking: true, ct);
        property.UpdateImageCaption(imageId, request.Caption);
        await db.SaveChangesAsync(ct);
        return ToDto(property.Images.Single(i => i.Id == imageId));
    }

    public async Task<ImageContent> OpenAsync(long propertyId, long imageId, CancellationToken ct)
    {
        var image = await scope.Properties(db.Properties.AsNoTracking()).Where(p => p.Id == propertyId)
                        .SelectMany(p => p.Images).Where(i => i.Id == imageId)
                        .Select(i => new { i.StorageKey, i.ContentType, i.OriginalFileName })
                        .SingleOrDefaultAsync(ct)
                    ?? throw new NotFoundException("Imagem", imageId);
        var stream = storage.OpenRead(image.StorageKey) ?? throw new NotFoundException("Arquivo da imagem", imageId);
        return new ImageContent(stream, image.ContentType, image.OriginalFileName);
    }

    private static IReadOnlyList<PropertyImageDto> List(Property p) => p.Images.OrderBy(i => i.SortOrder).Select(ToDto).ToList();

    internal static PropertyImageDto ToDto(PropertyImage i) => new(i.Id, i.OriginalFileName, i.ContentType, i.SizeBytes, i.Width, i.Height,
        i.SortOrder, i.IsMain, i.Caption, i.CreatedAt);

    private static ValidationException Invalid(string message) => new([new ValidationFailure("File", message)]);

    private static async Task<bool> CopyLimitedAsync(Stream source, Stream target, long max, CancellationToken ct)
    {
        var chunk = new byte[81920];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(chunk, ct)) > 0)
        {
            total += read;
            if (total > max) return false;
            await target.WriteAsync(chunk.AsMemory(0, read), ct);
        }
        return true;
    }

    /// <summary>Nome original apenas para exibição/download (sem caminho, sem caracteres de controle, até 200 caracteres).</summary>
    private static string SafeFileName(string fileName, string extension)
    {
        var name = Path.GetFileName(fileName.Replace('\\', '/'));
        name = new string(name.Where(c => !char.IsControl(c) && c is not ('"' or '<' or '>' or '|' or ':' or '*' or '?')).ToArray()).Trim();
        if (string.IsNullOrEmpty(name)) name = "imagem" + extension;
        return name.Length <= 200 ? name : name[..(200 - extension.Length)] + extension;
    }
}
