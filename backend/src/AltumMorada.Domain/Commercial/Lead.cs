using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Common;

namespace AltumMorada.Domain.Commercial;

public sealed record LeadDetails(
    string Name,
    string? Phone,
    string? Email,
    LeadSource Source,
    LeadInterest Interest,
    string? DesiredRegion,
    decimal? PriceMin,
    decimal? PriceMax,
    long? PropertyId);

/// <summary>
/// Lead do CRM (docs/business-rules.md §5). Mudanças de etapa e de responsável geram notas automáticas
/// (criadas pelo caso de uso em <see cref="LeadNote"/>, fora do agregado para não conflitar com edições).
/// </summary>
public class Lead : Entity, IAuditable, IVersioned, ISoftDeletable
{
    public string Name { get; private set; } = null!;
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    /// <summary>Telefone só com dígitos (sem DDI 55), para busca e deduplicação.</summary>
    public string? NormalizedPhone { get; private set; }
    public LeadSource Source { get; private set; }
    public LeadInterest Interest { get; private set; }
    public string? DesiredRegion { get; private set; }
    public decimal? PriceMin { get; private set; }
    public decimal? PriceMax { get; private set; }
    public long? PropertyId { get; private set; }
    public long? ClientId { get; private set; }
    public LeadStage Stage { get; private set; }
    public string? LostReason { get; private set; }
    public DateTime StageChangedAt { get; private set; }
    public long? AssignedBrokerId { get; private set; }
    public DateTime? AssignedAt { get; private set; }
    public AssignmentMode? AssignmentMode { get; private set; }

    public DateTime? DeletedAt { get; private set; }
    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }

    private Lead() { }

    public Lead(LeadDetails details, DateTime now)
    {
        Stage = LeadStage.Novo;
        StageChangedAt = now;
        Update(details);
    }

    public void Update(LeadDetails d)
    {
        if (string.IsNullOrWhiteSpace(d.Name)) throw Rule("leads.name_required", "Informe o nome do lead.");
        var phone = Clean(d.Phone);
        var email = Clean(d.Email)?.ToLowerInvariant();
        if (phone is null && email is null) throw Rule("leads.contact_required", "Informe telefone ou e-mail do lead.");
        if (email is not null && (!email.Contains('@') || email.StartsWith('@') || email.EndsWith('@')))
            throw Rule("leads.invalid_email", "E-mail inválido.");
        var normalized = phone is null ? null : ClientContact.NormalizePhone(phone);
        if (phone is not null && normalized!.Length is < 10 or > 11)
            throw Rule("leads.invalid_phone", "Telefone deve ter DDD + número (10 ou 11 dígitos).");
        if (d.PriceMin is < 0 || d.PriceMax is < 0) throw Rule("leads.negative_price", "A faixa de preço não pode ser negativa.");
        if (d.PriceMin is { } min && d.PriceMax is { } max && min > max)
            throw Rule("leads.invalid_price_range", "O preço máximo deve ser maior ou igual ao mínimo.");

        Name = d.Name.Trim();
        Phone = phone;
        Email = email;
        NormalizedPhone = normalized;
        Source = d.Source;
        Interest = d.Interest;
        DesiredRegion = Clean(d.DesiredRegion);
        PriceMin = d.PriceMin;
        PriceMax = d.PriceMax;
        PropertyId = d.PropertyId;
    }

    /// <summary>
    /// Move o lead no funil. Perdido exige motivo; Ganho/Perdido só são reabertos por quem pode (gerência).
    /// Retorna a etapa anterior.
    /// </summary>
    public LeadStage ChangeStage(LeadStage to, string? lostReason, bool canReopen, DateTime now)
    {
        if (to == Stage) throw Rule("leads.same_stage", "O lead já está nesta etapa.");
        if (LeadStages.IsClosed(Stage) && !canReopen)
            throw Rule("leads.reopen_forbidden", "Somente a gerência pode reabrir leads ganhos ou perdidos.");
        var reason = Clean(lostReason);
        if (to == LeadStage.Perdido && reason is null) throw Rule("leads.lost_reason_required", "Informe o motivo da perda.");

        var from = Stage;
        Stage = to;
        LostReason = to == LeadStage.Perdido ? reason![..Math.Min(reason!.Length, 500)] : null;
        StageChangedAt = now;
        return from;
    }

    /// <summary>Avanço automático (visita agendada, proposta, venda): só move para frente e nunca reabre.</summary>
    public bool AdvanceTo(LeadStage stage, DateTime now)
    {
        if (LeadStages.IsClosed(Stage) && stage != LeadStage.Ganho) return false;
        if (Stage == LeadStage.Perdido || stage <= Stage) return false;
        Stage = stage;
        LostReason = null;
        StageChangedAt = now;
        return true;
    }

    /// <summary>
    /// Atribui o responsável. A roleta só atribui leads sem responsável (proteção contra repetição); a atribuição
    /// manual pode trocar o responsável. Retorna o responsável anterior.
    /// </summary>
    public long? AssignTo(long brokerId, AssignmentMode mode, DateTime now)
    {
        if (mode == Commercial.AssignmentMode.RoundRobin && AssignedBrokerId is not null)
            throw Rule("leads.already_assigned", "O lead já possui responsável.");
        if (AssignedBrokerId == brokerId) throw Rule("leads.same_broker", "O lead já está com este corretor.");
        var previous = AssignedBrokerId;
        AssignedBrokerId = brokerId;
        AssignedAt = now;
        AssignmentMode = mode;
        return previous;
    }

    public void LinkClient(long clientId) => ClientId = clientId;

    public void Delete(DateTime now) => DeletedAt ??= now;

    private static BusinessRuleException Rule(string code, string message) => new(code, message);
    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}

/// <summary>Histórico do lead: notas manuais e registros automáticos (etapa, atribuição). Somente inclusão.</summary>
public class LeadNote : Entity
{
    public const int MaxLength = 2000;

    public long LeadId { get; private set; }
    public LeadNoteKind Kind { get; private set; }
    public string Content { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public long? CreatedById { get; private set; }

    private LeadNote() { }

    public LeadNote(long leadId, LeadNoteKind kind, string content, DateTime now, long? userId)
    {
        if (string.IsNullOrWhiteSpace(content)) throw new BusinessRuleException("leads.note_required", "Escreva o conteúdo da nota.");
        var text = content.Trim();
        if (text.Length > MaxLength) throw new BusinessRuleException("leads.note_too_long", $"A nota aceita no máximo {MaxLength} caracteres.");
        LeadId = leadId;
        Kind = kind;
        Content = text;
        CreatedAt = now;
        CreatedById = userId;
    }
}
