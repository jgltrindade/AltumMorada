using System.Buffers.Binary;

namespace AltumMorada.Application.Common;

public sealed record ImageInfo(string ContentType, string Extension, int Width, int Height);

/// <summary>
/// Identifica JPEG, PNG e WebP pela assinatura binária e lê as dimensões do cabeçalho.
/// Arquivos com extensão enganosa, assinatura desconhecida ou cabeçalho corrompido são rejeitados.
/// </summary>
public static class ImageInspector
{
    public const int MaxDimension = 20_000;

    public static ImageInfo? Inspect(ReadOnlySpan<byte> data)
    {
        var info = data switch
        {
            _ when IsPng(data) => Png(data),
            _ when IsJpeg(data) => Jpeg(data),
            _ when IsWebp(data) => Webp(data),
            _ => null,
        };
        return info is { Width: > 0 and <= MaxDimension, Height: > 0 and <= MaxDimension } ? info : null;
    }

    /// <summary>A extensão do nome original precisa corresponder ao formato detectado.</summary>
    public static bool ExtensionMatches(string fileName, ImageInfo info)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return info.Extension switch
        {
            ".jpg" => ext is ".jpg" or ".jpeg",
            _ => ext == info.Extension,
        };
    }

    private static bool IsPng(ReadOnlySpan<byte> d) => d.Length >= 24 && d[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
    private static bool IsJpeg(ReadOnlySpan<byte> d) => d.Length >= 4 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF;
    private static bool IsWebp(ReadOnlySpan<byte> d) => d.Length >= 30 && d[..4].SequenceEqual("RIFF"u8) && d[8..12].SequenceEqual("WEBP"u8);

    private static ImageInfo? Png(ReadOnlySpan<byte> d)
    {
        if (!d[12..16].SequenceEqual("IHDR"u8)) return null;
        var w = BinaryPrimitives.ReadInt32BigEndian(d[16..20]);
        var h = BinaryPrimitives.ReadInt32BigEndian(d[20..24]);
        return new ImageInfo("image/png", ".png", w, h);
    }

    private static ImageInfo? Jpeg(ReadOnlySpan<byte> d)
    {
        var i = 2;
        while (i + 9 < d.Length)
        {
            if (d[i] != 0xFF) return null;
            var marker = d[i + 1];
            if (marker == 0xFF) { i++; continue; }           // preenchimento
            if (marker is 0xD8 or 0x01 || marker is >= 0xD0 and <= 0xD7) { i += 2; continue; } // sem tamanho
            var length = BinaryPrimitives.ReadUInt16BigEndian(d[(i + 2)..(i + 4)]);
            if (length < 2) return null;
            // SOF0..SOF15, exceto DHT (C4), JPG (C8) e DAC (CC)
            if (marker is >= 0xC0 and <= 0xCF && marker is not (0xC4 or 0xC8 or 0xCC))
            {
                var h = BinaryPrimitives.ReadUInt16BigEndian(d[(i + 5)..(i + 7)]);
                var w = BinaryPrimitives.ReadUInt16BigEndian(d[(i + 7)..(i + 9)]);
                return new ImageInfo("image/jpeg", ".jpg", w, h);
            }
            if (marker == 0xDA) return null; // início dos dados sem SOF
            i += 2 + length;
        }
        return null;
    }

    private static ImageInfo? Webp(ReadOnlySpan<byte> d)
    {
        var chunk = d[12..16];
        if (chunk.SequenceEqual("VP8 "u8))
        {
            // Quadro-chave: assinatura 9D 01 2A, dimensões de 14 bits.
            if (d[23] != 0x9D || d[24] != 0x01 || d[25] != 0x2A) return null;
            var w = BinaryPrimitives.ReadUInt16LittleEndian(d[26..28]) & 0x3FFF;
            var h = BinaryPrimitives.ReadUInt16LittleEndian(d[28..30]) & 0x3FFF;
            return new ImageInfo("image/webp", ".webp", w, h);
        }
        if (chunk.SequenceEqual("VP8L"u8))
        {
            if (d[20] != 0x2F) return null;
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(d[21..25]);
            return new ImageInfo("image/webp", ".webp", (int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }
        if (chunk.SequenceEqual("VP8X"u8))
        {
            var w = 1 + (d[24] | d[25] << 8 | d[26] << 16);
            var h = 1 + (d[27] | d[28] << 8 | d[29] << 16);
            return new ImageInfo("image/webp", ".webp", w, h);
        }
        return null;
    }
}
