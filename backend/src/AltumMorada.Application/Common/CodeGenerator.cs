using AltumMorada.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Common;

public static class Sequences
{
    public const string Property = "property";
    public const string Negotiation = "negotiation";
    public const string Contract = "contract";
    public const string Transfer = "transfer";
    public const string Maintenance = "maintenance";

    /// <summary>Criadas antecipadamente pelo seed: a primeira inserção concorrente disputaria gap locks (deadlock).</summary>
    public static readonly IReadOnlyList<string> All = [Property, Negotiation, Contract, Transfer, Maintenance];
}

/// <summary>
/// Códigos legíveis sequenciais (ex.: IM-000001). Deve ser chamado dentro de uma transação:
/// a linha da sequência fica bloqueada (FOR UPDATE) até o commit, garantindo códigos únicos e sem lacunas por concorrência.
/// </summary>
public sealed class CodeGenerator(IAppDbContext db)
{
    public async Task<string> NextAsync(string sequence, string prefix, CancellationToken ct) =>
        $"{prefix}-{await NextNumberAsync(sequence, ct):D6}";

    /// <summary>Próximo número da sequência (mesmas garantias de <see cref="NextAsync"/>), para formatos próprios.</summary>
    public async Task<long> NextNumberAsync(string sequence, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("CodeGenerator exige uma transação ativa.");

        // Bloqueia primeiro (FOR UPDATE). Só cria a linha se ainda não existir (sequências novas); um INSERT IGNORE
        // antes do SELECT faria cada transação tomar bloqueio compartilhado na linha e causaria deadlock sob concorrência.
        var next = await LockAsync(sequence, ct);
        if (next.Count == 0)
        {
            await db.Database.ExecuteSqlAsync($"INSERT IGNORE INTO CodeSequences (Name, NextValue) VALUES ({sequence}, 1)", ct);
            next = await LockAsync(sequence, ct);
        }
        if (next.Count != 1) throw new InvalidOperationException($"Sequência {sequence} não encontrada.");
        await db.Database.ExecuteSqlAsync($"UPDATE CodeSequences SET NextValue = NextValue + 1 WHERE Name = {sequence}", ct);
        return next[0];
    }

    // Sem composição: FOR UPDATE não pode ficar dentro de subconsulta.
    private Task<List<long>> LockAsync(string sequence, CancellationToken ct) =>
        db.Database.SqlQuery<long>($"SELECT NextValue AS Value FROM CodeSequences WHERE Name = {sequence} FOR UPDATE").ToListAsync(ct);
}
