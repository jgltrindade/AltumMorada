namespace AltumMorada.Application.Abstractions;

/// <summary>
/// Armazenamento de arquivos (implementação local em disco). A chave é gerada pelo armazenamento
/// ({yyyy}/{MM}/{guid}{ext}) — nunca o nome enviado pelo usuário.
/// </summary>
public interface IFileStorage
{
    Task<string> SaveAsync(Stream content, string extension, CancellationToken ct);

    /// <summary>Abre o arquivo para leitura; null se não existir.</summary>
    Stream? OpenRead(string key);

    /// <summary>Remove o arquivo (ignora se já não existir).</summary>
    Task DeleteAsync(string key, CancellationToken ct);
}
