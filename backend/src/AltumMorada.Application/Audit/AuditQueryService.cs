using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Security;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Audit;

/// <summary>Filtros da consulta. Datas civis (America/Sao_Paulo), inclusive.</summary>
public sealed record AuditQuery(DateOnly? From = null, DateOnly? To = null, long? UserId = null, string? EntityType = null, string? EntityId = null,
    string? Action = null, string? Search = null, int Page = 1, int PageSize = 20) : PageRequest(Page, PageSize);

public sealed record AuditListItem(long Id, DateTime OccurredAt, long? UserId, string? UserName, string Action, string EntityType, string? EntityId,
    string? Summary, bool HasChanges);

/// <summary><c>Changes</c> é o JSON gravado (já sem campos sensíveis).</summary>
public sealed record AuditDetail(long Id, DateTime OccurredAt, long? UserId, string? UserName, string Action, string EntityType, string? EntityId,
    string? Summary, string? Changes, string? IpAddress, string? CorrelationId);

public sealed record AuditUserOption(long Id, string Name);

public sealed record AuditFilterOptions(IReadOnlyList<string> Actions, IReadOnlyList<string> EntityTypes, IReadOnlyList<AuditUserOption> Users);

/// <summary>Consulta da trilha de auditoria (audit.read). Somente leitura: a trilha não tem alteração nem exclusão.</summary>
public sealed class AuditQueryService(IAppDbContext db, ICurrentUser currentUser)
{
    public const int MaxPeriodDays = 366;

    public async Task<PagedResult<AuditListItem>> ListAsync(AuditQuery query, CancellationToken ct)
    {
        EnsureCanRead();
        var q = db.AuditLogs.AsNoTracking();

        if (query.From is { } from && query.To is { } to && to < from)
            throw new ValidationException([new ValidationFailure("To", "A data final deve ser igual ou posterior à inicial.")]);
        if (query.From is { } f && query.To is { } t && t.DayNumber - f.DayNumber + 1 > MaxPeriodDays)
            throw new ValidationException([new ValidationFailure("To", $"O período pode ter no máximo {MaxPeriodDays} dias.")]);
        if (query.From is { } start)
        {
            var startUtc = BusinessClock.StartOfDayUtc(start);
            q = q.Where(a => a.OccurredAt >= startUtc);
        }
        if (query.To is { } end)
        {
            var endUtc = BusinessClock.StartOfDayUtc(end.AddDays(1));
            q = q.Where(a => a.OccurredAt < endUtc);
        }
        if (query.UserId is { } userId) q = q.Where(a => a.UserId == userId);
        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            var type = query.EntityType.Trim();
            q = q.Where(a => a.EntityType == type);
        }
        if (!string.IsNullOrWhiteSpace(query.EntityId))
        {
            var id = query.EntityId.Trim();
            q = q.Where(a => a.EntityId == id);
        }
        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            var action = query.Action.Trim();
            q = q.Where(a => a.Action == action);
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(a => (a.Summary != null && a.Summary.Contains(s)) || (a.UserName != null && a.UserName.Contains(s)));
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id)
            .Skip((query.SafePage - 1) * query.SafePageSize).Take(query.SafePageSize)
            .Select(a => new AuditListItem(a.Id, a.OccurredAt, a.UserId, a.UserName, a.Action, a.EntityType, a.EntityId, a.Summary, a.Changes != null))
            .ToListAsync(ct);
        return new PagedResult<AuditListItem>(items, query.SafePage, query.SafePageSize, total);
    }

    public async Task<AuditDetail> GetAsync(long id, CancellationToken ct)
    {
        EnsureCanRead();
        return await db.AuditLogs.AsNoTracking().Where(a => a.Id == id)
            .Select(a => new AuditDetail(a.Id, a.OccurredAt, a.UserId, a.UserName, a.Action, a.EntityType, a.EntityId, a.Summary, a.Changes,
                a.IpAddress, a.CorrelationId))
            .SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Registro de auditoria", id);
    }

    /// <summary>Valores para os filtros: ações e entidades já registradas e usuários do sistema.</summary>
    public async Task<AuditFilterOptions> OptionsAsync(CancellationToken ct)
    {
        EnsureCanRead();
        var actions = await db.AuditLogs.AsNoTracking().Select(a => a.Action).Distinct().OrderBy(a => a).ToListAsync(ct);
        var types = await db.AuditLogs.AsNoTracking().Select(a => a.EntityType).Distinct().OrderBy(a => a).ToListAsync(ct);
        var users = await db.Users.AsNoTracking().OrderBy(u => u.Name).Select(u => new AuditUserOption(u.Id, u.Name)).ToListAsync(ct);
        return new AuditFilterOptions(actions, types, users);
    }

    private void EnsureCanRead()
    {
        if (!currentUser.HasPermission(Permissions.AuditRead)) throw new ForbiddenException();
    }
}
