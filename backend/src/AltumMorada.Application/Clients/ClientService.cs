using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Clients;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Security;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Clients;

/// <summary>
/// Cadastro de clientes. Documento único entre não excluídos (bloqueia); e-mail/telefone repetidos geram apenas
/// sugestão do cadastro existente (<see cref="FindDuplicatesAsync"/>), conforme docs/business-rules.md §4.
/// </summary>
public sealed class ClientService(
    IAppDbContext db,
    IAuditLogger audit,
    DataScope scope,
    TimeProvider clock,
    IValidator<ClientRequest> validator)
{
    public async Task<PagedResult<ClientListItem>> ListAsync(ClientListQuery query, CancellationToken ct)
    {
        var q = scope.Clients(db.Clients.AsNoTracking());
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            var digits = BrazilianDocument.OnlyDigits(s);
            var normalizedEmail = s.ToLowerInvariant();
            q = q.Where(c => c.Name.Contains(s) || (c.TradeName != null && c.TradeName.Contains(s))
                             || (digits.Length >= 3 && c.Document != null && c.Document.StartsWith(digits))
                             || c.Contacts.Any(k => k.NormalizedValue.Contains(normalizedEmail) || (digits.Length >= 4 && k.NormalizedValue.Contains(digits))));
        }
        q = query.Role switch
        {
            "buyer" => q.Where(c => c.IsBuyer),
            "tenant" => q.Where(c => c.IsTenant),
            "guarantor" => q.Where(c => c.IsGuarantor),
            "investor" => q.Where(c => c.IsInvestor),
            _ => q,
        };

        var page = new PageRequest(query.Page, query.PageSize);
        var total = await q.CountAsync(ct);
        var rows = await q.OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(c => new
            {
                c.Id, c.PersonType, c.Name, c.Document, c.IsBuyer, c.IsTenant, c.IsGuarantor, c.IsInvestor, c.CreatedAt,
                Email = c.Contacts.Where(k => k.Type == ContactType.Email).OrderByDescending(k => k.IsPrimary).Select(k => k.Value).FirstOrDefault(),
                Phone = c.Contacts.Where(k => k.Type != ContactType.Email).OrderByDescending(k => k.IsPrimary).Select(k => k.Value).FirstOrDefault(),
                City = c.Addresses.OrderByDescending(a => a.IsPrimary).Select(a => a.Address.City).FirstOrDefault(),
                ActiveInterests = c.Interests.Count(i => i.IsActive),
            })
            .ToListAsync(ct);

        var items = rows.Select(c => new ClientListItem(c.Id, c.PersonType, c.Name, c.Document is null ? null : BrazilianDocument.Mask(c.Document),
            c.Email, c.Phone, c.City, c.IsBuyer, c.IsTenant, c.IsGuarantor, c.IsInvestor, c.ActiveInterests, c.CreatedAt)).ToList();
        return new PagedResult<ClientListItem>(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<ClientDetail> GetAsync(long id, CancellationToken ct) =>
        ToDetail(await LoadAsync(scope.Clients(db.Clients.AsNoTracking()), id, ct));

    public async Task<ClientDetail> CreateAsync(ClientRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var client = new Client(request.PersonType, request.Name);
        Apply(client, request);
        await EnsureDocumentAvailableAsync(client.Document, null, ct);
        db.Clients.Add(client);
        await db.SaveChangesAsync(ct);

        audit.Log(AuditActions.Create, nameof(Client), client.Id.ToString(), $"Cliente cadastrado: {client.Name}",
            new { client.Name, client.PersonType, Document = BrazilianDocument.Mask(client.Document) });
        await db.SaveChangesAsync(ct);
        return ToDetail(client);
    }

    public async Task<ClientDetail> UpdateAsync(long id, ClientRequest request, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var client = await LoadAsync(scope.Clients(db.Clients), id, ct);
        if (request.Version != client.Version)
            throw new ConflictException("concurrency", "O cliente foi alterado por outra pessoa. Recarregue e tente novamente.");

        var before = new { client.Name, client.PersonType, Document = BrazilianDocument.Mask(client.Document), Contacts = client.Contacts.Count };
        Apply(client, request);
        await EnsureDocumentAvailableAsync(client.Document, id, ct);
        audit.Log(AuditActions.Update, nameof(Client), client.Id.ToString(), $"Cliente alterado: {client.Name}",
            new { before, after = new { client.Name, client.PersonType, Document = BrazilianDocument.Mask(client.Document), Contacts = client.Contacts.Count } });
        await db.SaveChangesAsync(ct);
        return ToDetail(client);
    }

    public async Task DeleteAsync(long id, CancellationToken ct)
    {
        var client = await LoadAsync(scope.Clients(db.Clients), id, ct);
        // Fases seguintes: bloquear quando houver contrato ativo, negociação ou lead vinculados.
        client.Delete(clock.GetUtcNow().UtcDateTime);
        audit.Log(AuditActions.Delete, nameof(Client), client.Id.ToString(), $"Cliente excluído: {client.Name}");
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Clientes existentes com o mesmo documento, e-mail ou telefone (normalizados). Busca em toda a base para evitar
    /// cadastro duplicado; para usuários com escopo restrito, retorna apenas o nome (sem dados de contato).
    /// </summary>
    public async Task<IReadOnlyList<ClientDuplicate>> FindDuplicatesAsync(DuplicateQuery query, CancellationToken ct)
    {
        var document = string.IsNullOrWhiteSpace(query.Document) ? null : BrazilianDocument.OnlyDigits(query.Document);
        var emails = Split(query.Emails).Select(e => ClientContact.Normalize(ContactType.Email, e)).Where(e => e.Contains('@')).ToList();
        var phones = Split(query.Phones).Select(ClientContact.NormalizePhone).Where(p => p.Length >= 10).ToList();
        var values = emails.Concat(phones).ToList();
        if (document is null && values.Count == 0) return [];

        var matches = await db.Clients.AsNoTracking()
            .Where(c => c.Id != query.ExcludeId
                        && ((document != null && c.Document == document) || c.Contacts.Any(k => values.Contains(k.NormalizedValue))))
            .OrderBy(c => c.Name)
            .Take(10)
            .Select(c => new { c.Id, c.Name, c.Document, Values = c.Contacts.Where(k => values.Contains(k.NormalizedValue)).Select(k => k.NormalizedValue).ToList() })
            .ToListAsync(ct);

        return matches.Select(m =>
        {
            var by = new List<string>();
            if (document is not null && m.Document == document) by.Add("documento");
            if (m.Values.Any(emails.Contains)) by.Add("e-mail");
            if (m.Values.Any(phones.Contains)) by.Add("telefone");
            return new ClientDuplicate(m.Id, m.Name, by);
        }).ToList();
    }

    private static IEnumerable<string> Split(string? csv) =>
        string.IsNullOrWhiteSpace(csv) ? [] : csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(20);

    private static void Apply(Client client, ClientRequest r)
    {
        client.Update(r.PersonType, r.Name, r.TradeName, r.Document, r.BirthDate, r.IsBuyer, r.IsTenant, r.IsGuarantor, r.IsInvestor, r.Notes);
        client.SetContacts((r.Contacts ?? []).Select(c => (c.Type, c.Value, c.IsPrimary, c.Label)));
        client.SetAddresses((r.Addresses ?? []).Select(a => (a.Type, a.Address.ToDomain(), a.IsPrimary)));
        client.SetInterests((r.Interests ?? []).Select(i => new ClientInterest(i.Purpose, i.PropertyTypes, i.Cities, i.Districts,
            i.PriceMin, i.PriceMax, i.BedroomsMin, i.ParkingMin, i.Notes, i.IsActive)));
    }

    private async Task EnsureDocumentAvailableAsync(string? document, long? exceptId, CancellationToken ct)
    {
        if (document is not null && await db.Clients.AnyAsync(c => c.Document == document && c.Id != exceptId, ct))
            throw new ValidationException([new ValidationFailure("Document", "Já existe um cliente com este CPF/CNPJ.")]);
    }

    private static async Task<Client> LoadAsync(IQueryable<Client> q, long id, CancellationToken ct) =>
        await q.Include(c => c.Contacts).Include(c => c.Addresses).Include(c => c.Interests).AsSplitQuery()
            .SingleOrDefaultAsync(c => c.Id == id, ct)
        ?? throw new NotFoundException("Cliente", id);

    private static ClientDetail ToDetail(Client c) => new(c.Id, c.PersonType, c.Name, c.TradeName, c.Document, c.BirthDate,
        c.IsBuyer, c.IsTenant, c.IsGuarantor, c.IsInvestor, c.Notes,
        c.Contacts.Select(k => new ClientContactDto(k.Type, k.Value, k.IsPrimary, k.Label)).ToList(),
        c.Addresses.Select(a => new ClientAddressDto(a.Type, AddressDto.From(a.Address), a.IsPrimary)).ToList(),
        c.Interests.Select(i => new ClientInterestDto(i.Purpose, i.PropertyTypes, i.Cities, i.Districts, i.PriceMin, i.PriceMax,
            i.BedroomsMin, i.ParkingMin, i.Notes, i.IsActive)).ToList(),
        c.CreatedAt, c.Version);
}
