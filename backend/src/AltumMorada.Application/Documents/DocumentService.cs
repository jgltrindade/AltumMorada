using System.Security.Cryptography;
using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Documents;
using AltumMorada.Domain.Security;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Documents;

public sealed record DocumentDto(long Id, DocumentTarget Target, long TargetId, string Title, DocumentCategory Category, string OriginalFileName,
    string ContentType, long SizeBytes, DateTime CreatedAt, long? CreatedById, string? CreatedByName, bool CanDelete);

public sealed record DocumentContent(Stream Content, string ContentType, string FileName);

internal static class DocumentAuditActions
{
    public const string Added = "DocumentAdded";
    public const string Removed = "DocumentRemoved";
    public const string Downloaded = "DocumentDownloaded";
}

/// <summary>
/// Documentos vinculados a imóveis, proprietários, clientes, contratos, negociações, garantias e manutenções
/// (docs/business-rules.md §8). Toda operação exige, além da permissão de documentos, a leitura da entidade de destino:
/// permissão do módulo (sem ela, 403) e escopo de dados do usuário (fora dele, 404). Download e remoção são auditados.
/// </summary>
public sealed class DocumentService(IAppDbContext db, IAuditLogger audit, DataScope scope, IFileStorage storage, TimeProvider clock)
{
    public async Task<IReadOnlyList<DocumentDto>> ListAsync(DocumentTarget target, long targetId, CancellationToken ct)
    {
        await EnsureCanReadAsync(target, targetId, ct);
        var rows = await ForTarget(db.Documents.AsNoTracking(), target, targetId).Where(d => d.DeletedAt == null)
            .OrderByDescending(d => d.CreatedAt).ThenByDescending(d => d.Id).ToListAsync(ct);
        return await ToDtosAsync(rows, ct);
    }

    public async Task<DocumentDto> UploadAsync(DocumentTarget target, long targetId, string? title, DocumentCategory category, Stream content,
        string fileName, CancellationToken ct)
    {
        await EnsureCanReadAsync(target, targetId, ct);
        var limits = await UploadLimits.LoadAsync(db, ct);
        using var buffer = new MemoryStream();
        if (!await CopyLimitedAsync(content, buffer, limits.MaxDocumentBytes, ct))
            throw Invalid("File", $"O arquivo excede o limite de {limits.MaxDocumentMb} MB.");
        if (buffer.Length == 0) throw Invalid("File", "O arquivo está vazio.");

        var bytes = buffer.GetBuffer().AsSpan(0, (int)buffer.Length);
        var info = DocumentInspector.Inspect(bytes) ?? throw Invalid("File", $"Formato não suportado. Envie {DocumentInspector.AcceptedDescription}.");
        if (!DocumentInspector.ExtensionMatches(fileName, info)) throw Invalid("File", "A extensão do arquivo não corresponde ao seu conteúdo.");
        var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var originalName = DocumentInspector.SafeFileName(fileName, info.Extension, "documento");
        var effectiveTitle = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(originalName) : title.Trim();
        if (effectiveTitle.Length > Document.TitleMaxLength) throw Invalid("Title", $"O título aceita até {Document.TitleMaxLength} caracteres.");

        // Verificação de conveniência (o mesmo arquivo duas vezes na mesma entidade); não é uma garantia sob concorrência.
        if (await ForTarget(db.Documents.AsNoTracking(), target, targetId).AnyAsync(d => d.DeletedAt == null && d.Sha256 == sha, ct))
            throw new BusinessRuleException("documents.duplicate", "Este arquivo já está anexado a este registro.");

        buffer.Position = 0;
        var key = await storage.SaveAsync(buffer, info.Extension, ct);
        try
        {
            // Duas gravações (o Id entra na auditoria) na mesma transação: nunca fica registro sem auditoria nem sem arquivo.
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var document = new Document(target, targetId, effectiveTitle, category, new StoredDocument(key, originalName, info.ContentType, buffer.Length, sha));
            db.Documents.Add(document);
            await db.SaveChangesAsync(ct);
            audit.Log(DocumentAuditActions.Added, nameof(Document), document.Id.ToString(), $"Documento \"{document.Title}\" anexado ({Describe(target)} #{targetId})",
                new { target, targetId, document.Title, document.Category, document.OriginalFileName, document.ContentType, document.SizeBytes });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return (await ToDtosAsync([document], ct))[0];
        }
        catch
        {
            // Sem o registro confirmado, o arquivo recém-gravado não pode ficar órfão.
            await storage.DeleteAsync(key, CancellationToken.None);
            throw;
        }
    }

    public async Task<DocumentContent> OpenAsync(long id, CancellationToken ct)
    {
        var document = await LoadAsync(id, tracking: false, ct);
        var stream = storage.OpenRead(document.StorageKey) ?? throw new NotFoundException("Arquivo do documento", id);
        try
        {
            // Documentos podem conter dados pessoais (LGPD): o acesso fica registrado.
            audit.Log(DocumentAuditActions.Downloaded, nameof(Document), document.Id.ToString(), $"Download do documento \"{document.Title}\"",
                new { document.Target, document.TargetId, document.OriginalFileName });
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await stream.DisposeAsync();
            throw;
        }
        return new DocumentContent(stream, document.ContentType, document.OriginalFileName);
    }

    /// <summary>Exclusão lógica. Sem <c>records.all</c>, o usuário só remove documentos que ele mesmo enviou.</summary>
    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        var document = await LoadAsync(id, tracking: true, ct);
        if (!CanDelete(document.CreatedById)) throw new ForbiddenException("Somente quem enviou o documento ou um gestor pode removê-lo.");
        document.Delete(scope.UserIdOrNull, clock.UtcNow());
        audit.Log(DocumentAuditActions.Removed, nameof(Document), document.Id.ToString(), $"Documento \"{document.Title}\" removido",
            new { document.Target, document.TargetId, document.Title, document.OriginalFileName });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Filtra os documentos pelo registro de destino.</summary>
    internal static IQueryable<Document> ForTarget(IQueryable<Document> q, DocumentTarget target, long id) => target switch
    {
        DocumentTarget.Imovel => q.Where(d => d.PropertyId == id),
        DocumentTarget.Proprietario => q.Where(d => d.OwnerId == id),
        DocumentTarget.Cliente => q.Where(d => d.ClientId == id),
        DocumentTarget.Contrato => q.Where(d => d.RentalContractId == id),
        DocumentTarget.Negociacao => q.Where(d => d.NegotiationId == id),
        DocumentTarget.Garantia => q.Where(d => d.RentalGuaranteeId == id),
        DocumentTarget.Manutencao => q.Where(d => d.MaintenanceRequestId == id),
        _ => throw new ArgumentOutOfRangeException(nameof(target)),
    };

    private async Task<Document> LoadAsync(long id, bool tracking, CancellationToken ct)
    {
        var q = tracking ? db.Documents : db.Documents.AsNoTracking();
        var document = await q.SingleOrDefaultAsync(d => d.Id == id && d.DeletedAt == null, ct) ?? throw new NotFoundException("Documento", id);
        await EnsureCanReadAsync(document.Target, document.TargetId, ct);
        return document;
    }

    /// <summary>Permissão de leitura do módulo da entidade (403) e escopo de dados do usuário (404).</summary>
    private async Task EnsureCanReadAsync(DocumentTarget target, long id, CancellationToken ct)
    {
        var permission = target switch
        {
            DocumentTarget.Imovel => Permissions.PropertiesRead,
            DocumentTarget.Proprietario => Permissions.OwnersRead,
            DocumentTarget.Cliente => Permissions.ClientsRead,
            DocumentTarget.Contrato or DocumentTarget.Garantia => Permissions.ContractsRead,
            DocumentTarget.Negociacao => Permissions.NegotiationsRead,
            DocumentTarget.Manutencao => Permissions.MaintenanceRead,
            _ => throw new ArgumentOutOfRangeException(nameof(target)),
        };
        if (!scope.Has(permission)) throw new ForbiddenException("Sem permissão para consultar este tipo de registro.");

        var exists = target switch
        {
            DocumentTarget.Imovel => await scope.Properties(db.Properties.AsNoTracking()).AnyAsync(x => x.Id == id, ct),
            DocumentTarget.Proprietario => await scope.Owners(db.Owners.AsNoTracking(), db.Properties).AnyAsync(x => x.Id == id, ct),
            DocumentTarget.Cliente => await scope.Clients(db.Clients.AsNoTracking()).AnyAsync(x => x.Id == id, ct),
            DocumentTarget.Contrato => await scope.Contracts(db.RentalContracts.AsNoTracking()).AnyAsync(x => x.Id == id, ct),
            DocumentTarget.Negociacao => await scope.Negotiations(db.Negotiations.AsNoTracking()).AnyAsync(x => x.Id == id, ct),
            DocumentTarget.Garantia => await GuaranteeInScopeAsync(id, ct),
            DocumentTarget.Manutencao => await scope.Maintenance(db.MaintenanceRequests.AsNoTracking()).AnyAsync(x => x.Id == id, ct),
            _ => false,
        };
        if (!exists) throw new NotFoundException(Describe(target), id);
    }

    private Task<bool> GuaranteeInScopeAsync(long id, CancellationToken ct)
    {
        var contracts = scope.Contracts(db.RentalContracts.AsNoTracking());
        return db.RentalGuarantees.AsNoTracking().AnyAsync(g => g.Id == id && contracts.Any(c => c.Id == g.ContractId), ct);
    }

    private bool CanDelete(long? createdById) => scope.All || (createdById is { } c && c == scope.CurrentUserId);

    private async Task<IReadOnlyList<DocumentDto>> ToDtosAsync(IReadOnlyList<Document> rows, CancellationToken ct)
    {
        var userIds = rows.Where(r => r.CreatedById != null).Select(r => r.CreatedById!.Value).Distinct().ToList();
        var names = userIds.Count == 0 ? new Dictionary<long, string>()
            : await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, ct);
        return rows.Select(d => new DocumentDto(d.Id, d.Target, d.TargetId, d.Title, d.Category, d.OriginalFileName, d.ContentType, d.SizeBytes,
            d.CreatedAt, d.CreatedById, d.CreatedById is { } u ? names.GetValueOrDefault(u) : null, CanDelete(d.CreatedById))).ToList();
    }

    private static string Describe(DocumentTarget target) => target switch
    {
        DocumentTarget.Imovel => "Imóvel",
        DocumentTarget.Proprietario => "Proprietário",
        DocumentTarget.Cliente => "Cliente",
        DocumentTarget.Contrato => "Contrato",
        DocumentTarget.Negociacao => "Negociação",
        DocumentTarget.Garantia => "Garantia",
        _ => "Manutenção",
    };

    private static ValidationException Invalid(string field, string message) => new([new ValidationFailure(field, message)]);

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
}
