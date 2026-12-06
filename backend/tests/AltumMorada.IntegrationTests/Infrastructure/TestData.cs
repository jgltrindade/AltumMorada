using System.Buffers.Binary;
using System.Security.Cryptography;

namespace AltumMorada.IntegrationTests.Infrastructure;

/// <summary>Documentos válidos e únicos (o banco é compartilhado entre os testes) e imagens mínimas.</summary>
public static class TestData
{
    public static string Cpf()
    {
        var d = Enumerable.Range(0, 9).Select(_ => RandomNumberGenerator.GetInt32(10)).ToList();
        if (d.Distinct().Count() == 1) d[0] = (d[0] + 1) % 10;
        d.Add(Check(d, 10));
        d.Add(Check(d, 11));
        return string.Concat(d);

        static int Check(List<int> digits, int weight)
        {
            var sum = digits.Select((x, i) => x * (weight - i)).Sum();
            var r = sum % 11;
            return r < 2 ? 0 : 11 - r;
        }
    }

    public static string Cnpj()
    {
        var d = Enumerable.Range(0, 8).Select(_ => RandomNumberGenerator.GetInt32(10)).Concat([0, 0, 0, 1]).ToList();
        int[] w1 = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        int[] w2 = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        d.Add(Check(d, w1));
        d.Add(Check(d, w2));
        return string.Concat(d);

        static int Check(List<int> digits, int[] weights)
        {
            var r = digits.Select((x, i) => x * weights[i]).Sum() % 11;
            return r < 2 ? 0 : 11 - r;
        }
    }

    /// <summary>PNG com cabeçalho válido e conteúdo aleatório (SHA-256 distinto a cada chamada).</summary>
    public static byte[] Png(int width = 640, int height = 480)
    {
        var d = new byte[33 + 64];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(d, 0);
        BinaryPrimitives.WriteInt32BigEndian(d.AsSpan(8), 13);
        "IHDR"u8.CopyTo(d.AsSpan(12));
        BinaryPrimitives.WriteInt32BigEndian(d.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(d.AsSpan(20), height);
        RandomNumberGenerator.Fill(d.AsSpan(33));
        return d;
    }

    /// <summary>PDF mínimo (cabeçalho e marcador final) com conteúdo aleatório.</summary>
    public static byte[] Pdf()
    {
        var body = new byte[256];
        RandomNumberGenerator.Fill(body);
        return [.. "%PDF-1.7\n"u8.ToArray(), .. body, .. "\n%%EOF\n"u8.ToArray()];
    }
}
