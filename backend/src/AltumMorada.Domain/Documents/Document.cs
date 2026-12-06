using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Documents;

public enum DocumentCategory { Contrato, Identificacao, Comprovante, Matricula, Laudo, Vistoria, Apolice, Outro }

/// <summary>Entidade à qual o documento pertence (exatamente uma; docs/business-rules.md §8).</summary>
public enum DocumentTarget { Imovel, Proprietario, Cliente, Contrato, Negociacao, Garantia, Manutencao }

/// <summary>Arquivo já validado e gravado no storage.</summary>
public sealed record StoredDocument(string StorageKey, string OriginalFileName, string ContentType, long SizeBytes, string Sha256);

/// <summary>
/// Documento anexado a uma entidade. O arquivo fica no disco local (nome físico gerado) e só é baixado pela API, com a
/// autorização de leitura da entidade de destino. Exclusão é lógica: o registro e o arquivo são preservados para a
/// trilha de auditoria e eventuais obrigações legais de guarda.
/// </summary>
public class Document : Entity, IAuditable, ISoftDeletable
{
    public const int TitleMaxLength = 150;

    public string Title { get; private set; } = null!;
    public DocumentCategory Category { get; private set; }
    public string StorageKey { get; private set; } = null!;
    public string OriginalFileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long SizeBytes { get; private set; }
    public string Sha256 { get; private set; } = null!;
    public long? PropertyId { get; private set; }
    public long? OwnerId { get; private set; }
    public long? ClientId { get; private set; }
    public long? RentalContractId { get; private set; }
    public long? NegotiationId { get; private set; }
    public long? RentalGuaranteeId { get; private set; }
    public long? MaintenanceRequestId { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public long? DeletedById { get; private set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    private Document() { }

    public Document(DocumentTarget target, long targetId, string title, DocumentCategory category, StoredDocument file)
    {
        if (targetId <= 0) throw new ArgumentOutOfRangeException(nameof(targetId));
        if (string.IsNullOrWhiteSpace(title)) throw Rule("documents.title_required", "Informe o título do documento.");
        if (title.Trim().Length > TitleMaxLength) throw Rule("documents.title_length", $"O título aceita até {TitleMaxLength} caracteres.");
        Title = title.Trim();
        Category = category;
        StorageKey = file.StorageKey;
        OriginalFileName = file.OriginalFileName;
        ContentType = file.ContentType;
        SizeBytes = file.SizeBytes;
        Sha256 = file.Sha256;
        switch (target)
        {
            case DocumentTarget.Imovel: PropertyId = targetId; break;
            case DocumentTarget.Proprietario: OwnerId = targetId; break;
            case DocumentTarget.Cliente: ClientId = targetId; break;
            case DocumentTarget.Contrato: RentalContractId = targetId; break;
            case DocumentTarget.Negociacao: NegotiationId = targetId; break;
            case DocumentTarget.Garantia: RentalGuaranteeId = targetId; break;
            case DocumentTarget.Manutencao: MaintenanceRequestId = targetId; break;
            default: throw new ArgumentOutOfRangeException(nameof(target));
        }
    }

    public DocumentTarget Target =>
        PropertyId is not null ? DocumentTarget.Imovel
        : OwnerId is not null ? DocumentTarget.Proprietario
        : ClientId is not null ? DocumentTarget.Cliente
        : RentalContractId is not null ? DocumentTarget.Contrato
        : NegotiationId is not null ? DocumentTarget.Negociacao
        : RentalGuaranteeId is not null ? DocumentTarget.Garantia
        : DocumentTarget.Manutencao;

    public long TargetId => PropertyId ?? OwnerId ?? ClientId ?? RentalContractId ?? NegotiationId ?? RentalGuaranteeId ?? MaintenanceRequestId ?? 0;

    public bool IsDeleted => DeletedAt is not null;

    public void Delete(long? userId, DateTime now)
    {
        if (IsDeleted) throw Rule("documents.already_deleted", "O documento já foi removido.");
        DeletedAt = now;
        DeletedById = userId;
    }

    private static BusinessRuleException Rule(string code, string message) => new(code, message);
}
