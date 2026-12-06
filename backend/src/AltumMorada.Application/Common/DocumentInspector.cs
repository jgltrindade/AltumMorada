namespace AltumMorada.Application.Common;

public sealed record DocumentFileInfo(string ContentType, string Extension);

/// <summary>
/// Identifica os formatos aceitos como documento pela assinatura binária: PDF (cabeçalho <c>%PDF-</c> e marcador
/// <c>%%EOF</c> no final) e as imagens aceitas pela galeria (JPEG, PNG, WebP). A extensão do nome enviado precisa
/// corresponder ao formato detectado; o nome nunca é usado no disco.
/// </summary>
public static class DocumentInspector
{
    public const string AcceptedDescription = "PDF, JPG, PNG ou WebP";

    public static DocumentFileInfo? Inspect(ReadOnlySpan<byte> data)
    {
        if (IsPdf(data)) return new DocumentFileInfo("application/pdf", ".pdf");
        return ImageInspector.Inspect(data) is { } image ? new DocumentFileInfo(image.ContentType, image.Extension) : null;
    }

    public static bool ExtensionMatches(string fileName, DocumentFileInfo info)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return info.Extension switch
        {
            ".jpg" => ext is ".jpg" or ".jpeg",
            _ => ext == info.Extension,
        };
    }

    /// <summary>Nome original apenas para exibição/download (sem caminho, sem caracteres de controle, até 200 caracteres).</summary>
    public static string SafeFileName(string fileName, string extension, string fallback)
    {
        var name = Path.GetFileName(fileName.Replace('\\', '/'));
        name = new string(name.Where(c => !char.IsControl(c) && c is not ('"' or '<' or '>' or '|' or ':' or '*' or '?')).ToArray()).Trim();
        if (string.IsNullOrEmpty(name)) name = fallback + extension;
        return name.Length <= 200 ? name : name[..(200 - extension.Length)] + extension;
    }

    private static bool IsPdf(ReadOnlySpan<byte> d)
    {
        if (d.Length < 16 || !d[..5].SequenceEqual("%PDF-"u8)) return false;
        // Arquivos gerados por editores podem ter bytes após o último %%EOF (quebras de linha, assinaturas incrementais).
        var tail = d[Math.Max(0, d.Length - 2048)..];
        return tail.IndexOf("%%EOF"u8) >= 0;
    }
}
