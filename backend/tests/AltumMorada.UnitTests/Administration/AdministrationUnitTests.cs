using System.Text;
using AltumMorada.Application.Common;
using AltumMorada.Application.Reports;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Documents;

namespace AltumMorada.UnitTests.Administration;

public class AgingBucketTests
{
    [Theory]
    [InlineData(1, AgingBucket.Ate30)]
    [InlineData(30, AgingBucket.Ate30)]
    [InlineData(31, AgingBucket.De31a60)]
    [InlineData(60, AgingBucket.De31a60)]
    [InlineData(61, AgingBucket.De61a90)]
    [InlineData(90, AgingBucket.De61a90)]
    [InlineData(91, AgingBucket.Acima90)]
    [InlineData(800, AgingBucket.Acima90)]
    public void Days_overdue_fall_in_the_expected_bucket(int days, AgingBucket expected) =>
        Assert.Equal(expected, ReportService.BucketOf(days));
}

public class BusinessClockTests
{
    [Fact]
    public void Start_of_civil_day_is_converted_from_Sao_Paulo_to_utc()
    {
        // Sem horário de verão desde 2019: meia-noite em São Paulo = 03:00 UTC.
        var start = BusinessClock.StartOfDayUtc(new DateOnly(2026, 12, 6));
        Assert.Equal(new DateTime(2026, 12, 6, 3, 0, 0, DateTimeKind.Utc), start);
        Assert.Equal(DateTimeKind.Utc, start.Kind);
    }
}

public class DocumentInspectorTests
{
    private static byte[] Pdf(string tail = "\n%%EOF\n") => Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj << >> endobj\ntrailer" + tail);

    [Fact]
    public void Pdf_requires_header_and_end_marker()
    {
        var info = DocumentInspector.Inspect(Pdf());
        Assert.Equal("application/pdf", info?.ContentType);
        Assert.Equal(".pdf", info?.Extension);
        Assert.NotNull(DocumentInspector.Inspect(Pdf("\n%%EOF\n\n\r\n"))); // bytes após o marcador
        Assert.Null(DocumentInspector.Inspect(Pdf("\nsem marcador final")));
        Assert.Null(DocumentInspector.Inspect(Encoding.ASCII.GetBytes("MZ\x90\0executavel qualquer %%EOF")));
        Assert.Null(DocumentInspector.Inspect("%PDF-"u8));
    }

    [Theory]
    [InlineData("laudo.pdf", true)]
    [InlineData("LAUDO.PDF", true)]
    [InlineData("laudo.png", false)]
    [InlineData("laudo", false)]
    [InlineData("laudo.pdf.exe", false)]
    public void Extension_must_match_detected_content(string fileName, bool matches) =>
        Assert.Equal(matches, DocumentInspector.ExtensionMatches(fileName, new DocumentFileInfo("application/pdf", ".pdf")));

    [Fact]
    public void Jpeg_accepts_both_extensions()
    {
        var jpeg = new DocumentFileInfo("image/jpeg", ".jpg");
        Assert.True(DocumentInspector.ExtensionMatches("foto.jpeg", jpeg));
        Assert.True(DocumentInspector.ExtensionMatches("foto.JPG", jpeg));
    }

    [Fact]
    public void Safe_file_name_strips_paths_and_unsafe_characters()
    {
        Assert.Equal("contrato.pdf", DocumentInspector.SafeFileName(@"C:\Users\x\contrato.pdf", ".pdf", "documento"));
        Assert.Equal("contrato.pdf", DocumentInspector.SafeFileName("../../etc/contrato.pdf", ".pdf", "documento"));
        Assert.Equal("ab.pdf", DocumentInspector.SafeFileName("a\"<>|*?b.pdf", ".pdf", "documento"));
        Assert.Equal("documento.pdf", DocumentInspector.SafeFileName("\u0001", ".pdf", "documento"));
        var longName = DocumentInspector.SafeFileName(new string('a', 300) + ".pdf", ".pdf", "documento");
        Assert.Equal(200, longName.Length);
        Assert.EndsWith(".pdf", longName);
    }
}

public class DocumentEntityTests
{
    private static readonly StoredDocument File = new("k/abc.pdf", "abc.pdf", "application/pdf", 10, new string('a', 64));

    [Theory]
    [InlineData(DocumentTarget.Imovel)]
    [InlineData(DocumentTarget.Proprietario)]
    [InlineData(DocumentTarget.Cliente)]
    [InlineData(DocumentTarget.Contrato)]
    [InlineData(DocumentTarget.Negociacao)]
    [InlineData(DocumentTarget.Garantia)]
    [InlineData(DocumentTarget.Manutencao)]
    public void Target_is_set_on_exactly_one_foreign_key(DocumentTarget target)
    {
        var d = new Document(target, 42, "  Laudo  ", DocumentCategory.Laudo, File);
        Assert.Equal(target, d.Target);
        Assert.Equal(42, d.TargetId);
        Assert.Equal("Laudo", d.Title);
        long?[] keys = [d.PropertyId, d.OwnerId, d.ClientId, d.RentalContractId, d.NegotiationId, d.RentalGuaranteeId, d.MaintenanceRequestId];
        Assert.Equal(1, keys.Count(k => k is not null));
    }

    [Fact]
    public void Title_is_required_and_limited()
    {
        Assert.Equal("documents.title_required",
            Assert.Throws<BusinessRuleException>(() => new Document(DocumentTarget.Imovel, 1, " ", DocumentCategory.Outro, File)).Code);
        Assert.Equal("documents.title_length", Assert.Throws<BusinessRuleException>(() =>
            new Document(DocumentTarget.Imovel, 1, new string('x', Document.TitleMaxLength + 1), DocumentCategory.Outro, File)).Code);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Document(DocumentTarget.Imovel, 0, "x", DocumentCategory.Outro, File));
    }

    [Fact]
    public void Delete_is_logical_and_happens_once()
    {
        var d = new Document(DocumentTarget.Cliente, 7, "RG", DocumentCategory.Identificacao, File);
        var now = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
        d.Delete(3, now);
        Assert.True(d.IsDeleted);
        Assert.Equal(now, d.DeletedAt);
        Assert.Equal(3, d.DeletedById);
        Assert.Equal("documents.already_deleted", Assert.Throws<BusinessRuleException>(() => d.Delete(3, now)).Code);
    }
}
