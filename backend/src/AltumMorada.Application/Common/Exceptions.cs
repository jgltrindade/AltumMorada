namespace AltumMorada.Application.Common;

public sealed class NotFoundException(string entity, object key)
    : Exception($"{entity} '{key}' não encontrado(a).")
{
    public string Entity { get; } = entity;
}

public sealed class ForbiddenException(string message = "Operação não permitida para o usuário atual.") : Exception(message);

/// <summary>Conflito de concorrência otimista ou de unicidade.</summary>
public sealed class ConflictException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
