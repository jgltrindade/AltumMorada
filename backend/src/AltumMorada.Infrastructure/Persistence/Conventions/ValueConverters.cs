using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AltumMorada.Infrastructure.Persistence.Conventions;

/// <summary>
/// Garante DateTime com Kind=Utc ao ler e converte para UTC ao gravar.
/// O MySQL não guarda fuso; por convenção, toda coluna DATETIME(6) é UTC.
/// </summary>
internal sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

/// <summary>
/// O provedor MySql.EntityFrameworkCore 10 não lê DATE como DateOnly (InvalidCastException; ver spike em
/// docs/architecture.md §4). Convertemos para DateTime à meia-noite. Consequência: em consultas LINQ, evitar
/// métodos de DateOnly como AddDays — calcular os limites em C# e comparar.
/// </summary>
internal sealed class DateOnlyConverter() : ValueConverter<DateOnly, DateTime>(
    d => d.ToDateTime(TimeOnly.MinValue),
    dt => DateOnly.FromDateTime(dt));
