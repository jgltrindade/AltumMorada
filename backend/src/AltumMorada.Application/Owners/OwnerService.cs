using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Owners;
using AltumMorada.Domain.Security;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Owners;

/// <summary>Cadastro de proprietários (docs/business-rules.md §4).</summary>
public sealed class OwnerService(
    IAppDbContext db,
    IAuditLogger audit,
    ICurrentUser currentUser,
    DataScope scope,
    TimeProvider clock,
    IValidator<OwnerRequest> validator)
{
    public async Task<PagedResult<OwnerListItem>> ListAsync(OwnerListQuery query, CancellationToken ct)
    {
        var q = scope.Owners(db.Owners.AsNoTracking(), db.Properties);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            var digits = BrazilianDocument.OnlyDigits(s);
            q = q.Where(o => o.Name.Contains(s) || (o.TradeName != null && o.TradeName.Contains(s)) || (o.Email != null && o.Email.Contains(s))
                             || (digits.Length >= 3 && scope.SeesFullOwnerData && o.Document.StartsWith(digits)));
        }

        var page = new PageRequest(query.Page, query.PageSize);
        var total = await q.CountAsync(ct);
        var rows = await q.OrderBy(o => o.Name).ThenBy(o => o.Id)
            .Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(o => new
            {
                o.Id, o.PersonType, o.Name, o.TradeName, o.Document, o.Email, o.Phone, o.Address.City, o.Address.State,
                PropertyCount = db.PropertyOwners.Count(po => po.OwnerId == o.Id && po.EndDate == null),
            })
            .ToListAsync(ct);

        var items = rows.Select(o => new OwnerListItem(o.Id, o.PersonType, o.Name, o.TradeName, BrazilianDocument.Mask(o.Document),
            o.Email, o.Phone, o.City, o.State, o.PropertyCount)).ToList();
        return new PagedResult<OwnerListItem>(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<OwnerDetail> GetAsync(long id, CancellationToken ct)
    {
        var owner = await scope.Owners(db.Owners.AsNoTracking(), db.Properties).SingleOrDefaultAsync(o => o.Id == id, ct)
                    ?? throw new NotFoundException("Proprietário", id);
        return await ToDetailAsync(owner, ct);
    }

    public async Task<OwnerDetail> CreateAsync(OwnerRequest request, CancellationToken ct)
    {
        EnsureCanWrite();
        await validator.ValidateAndThrowAsync(request, ct);
        var document = BrazilianDocument.OnlyDigits(request.Document);
        await EnsureDocumentAvailableAsync(document, null, ct);

        var owner = new Owner(request.PersonType, request.Name, document);
        Apply(owner, request);
        db.Owners.Add(owner);
        await db.SaveChangesAsync(ct);

        audit.Log(AuditActions.Create, nameof(Owner), owner.Id.ToString(), $"Proprietário cadastrado: {owner.Name}",
            new { owner.Name, owner.PersonType, Document = BrazilianDocument.Mask(owner.Document) });
        await db.SaveChangesAsync(ct);
        return await ToDetailAsync(owner, ct);
    }

    public async Task<OwnerDetail> UpdateAsync(long id, OwnerRequest request, CancellationToken ct)
    {
        EnsureCanWrite();
        await validator.ValidateAndThrowAsync(request, ct);
        var owner = await db.Owners.SingleOrDefaultAsync(o => o.Id == id, ct) ?? throw new NotFoundException("Proprietário", id);
        if (request.Version != owner.Version)
            throw new ConflictException("concurrency", "O proprietário foi alterado por outra pessoa. Recarregue e tente novamente.");

        var document = BrazilianDocument.OnlyDigits(request.Document);
        await EnsureDocumentAvailableAsync(document, id, ct);
        var before = Snapshot(owner);
        owner.SetIdentity(request.PersonType, request.Name, document);
        Apply(owner, request);

        audit.Log(AuditActions.Update, nameof(Owner), owner.Id.ToString(), $"Proprietário alterado: {owner.Name}", new { before, after = Snapshot(owner) });
        await db.SaveChangesAsync(ct);
        return await ToDetailAsync(owner, ct);
    }

    /// <summary>Exclusão lógica; bloqueada enquanto houver vínculo vigente com imóvel.</summary>
    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        EnsureCanWrite();
        var owner = await db.Owners.SingleOrDefaultAsync(o => o.Id == id, ct) ?? throw new NotFoundException("Proprietário", id);
        if (await db.PropertyOwners.AnyAsync(po => po.OwnerId == id && po.EndDate == null, ct))
            throw new BusinessRuleException("owners.has_properties", "O proprietário possui imóveis vinculados. Encerre os vínculos antes de excluir.");
        owner.Delete(clock.GetUtcNow().UtcDateTime);
        audit.Log(AuditActions.Delete, nameof(Owner), owner.Id.ToString(), $"Proprietário excluído: {owner.Name}");
        await db.SaveChangesAsync(ct);
    }

    private void Apply(Owner owner, OwnerRequest r)
    {
        owner.UpdateDetails(r.TradeName, r.StateRegistration, r.BirthDate, r.Email, r.Phone, r.WhatsApp,
            (r.Address ?? AddressDto.Empty).ToDomain(), r.Notes);
        // Dados bancários só são gravados por quem pode lê-los; sem a permissão, os valores atuais são preservados.
        if (scope.SeesBankData && r.Bank is { } b)
            owner.UpdateBankData(b.BankName, b.BankBranch, b.BankAccount, b.BankAccountType, b.PixKey);
    }

    private void EnsureCanWrite()
    {
        if (!currentUser.HasPermission(Permissions.OwnersWrite)) throw new ForbiddenException();
    }

    private async Task EnsureDocumentAvailableAsync(string document, long? exceptId, CancellationToken ct)
    {
        if (await db.Owners.AnyAsync(o => o.Document == document && o.Id != exceptId, ct))
            throw new ValidationException([new ValidationFailure("Document", "Já existe um proprietário com este CPF/CNPJ.")]);
    }

    private static object Snapshot(Owner o) => new
    {
        o.Name, o.TradeName, o.PersonType, Document = BrazilianDocument.Mask(o.Document), o.Email, o.Phone, o.WhatsApp,
        o.Address.City, o.Address.State,
        BankAccount = o.BankAccount is { Length: > 4 } acc ? "****" + acc[^4..] : o.BankAccount is null ? null : "****",
        HasPixKey = o.PixKey is not null,
    };

    private async Task<OwnerDetail> ToDetailAsync(Owner o, CancellationToken ct)
    {
        var properties = await scope.Properties(db.Properties.AsNoTracking())
            .SelectMany(p => p.Owners.Where(po => po.OwnerId == o.Id && po.EndDate == null)
                .Select(po => new OwnerPropertyRef(p.Id, p.Code, p.Title, po.SharePercent, po.StartDate)))
            .ToListAsync(ct);

        var full = scope.SeesFullOwnerData;
        var bank = scope.SeesBankData ? new OwnerBankData(o.BankName, o.BankBranch, o.BankAccount, o.BankAccountType, o.PixKey) : null;
        return new OwnerDetail(o.Id, o.PersonType, o.Name, o.TradeName, full ? o.Document : BrazilianDocument.Mask(o.Document), !full,
            full ? o.StateRegistration : null, full ? o.BirthDate : null, o.Email, o.Phone, o.WhatsApp,
            full ? AddressDto.From(o.Address) : AddressDto.Empty, full ? o.Notes : null, bank,
            properties.OrderBy(p => p.Code).ToList(), o.CreatedAt, o.Version);
    }
}
