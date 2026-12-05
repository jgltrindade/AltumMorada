namespace AltumMorada.Domain.Common;

/// <summary>Entidade com chave primária numérica gerada pelo banco.</summary>
public abstract class Entity
{
    public long Id { get; protected set; }
}

/// <summary>Entidade com trilha de criação/alteração preenchida automaticamente na persistência.</summary>
public interface IAuditable
{
    DateTime CreatedAt { get; set; }
    long? CreatedById { get; set; }
    DateTime? UpdatedAt { get; set; }
    long? UpdatedById { get; set; }
}

/// <summary>Entidade com token de concorrência otimista, incrementado a cada alteração.</summary>
public interface IVersioned
{
    int Version { get; set; }
}

/// <summary>Entidade com exclusão lógica.</summary>
public interface ISoftDeletable
{
    DateTime? DeletedAt { get; }
}

/// <summary>
/// Propriedade operacional cuja alteração não incrementa <see cref="IVersioned.Version"/>
/// (ex.: contadores de login). Evita conflitos de concorrência em operações frequentes e não editoriais.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotVersionedAttribute : Attribute;
