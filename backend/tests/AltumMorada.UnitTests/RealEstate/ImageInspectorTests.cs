using System.Buffers.Binary;
using AltumMorada.Application.Common;

namespace AltumMorada.UnitTests.RealEstate;

public class ImageInspectorTests
{
    public static byte[] Png(int width, int height)
    {
        var d = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(d, 0);
        BinaryPrimitives.WriteInt32BigEndian(d.AsSpan(8), 13);
        "IHDR"u8.CopyTo(d.AsSpan(12));
        BinaryPrimitives.WriteInt32BigEndian(d.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(d.AsSpan(20), height);
        return d;
    }

    private static byte[] Jpeg(ushort width, ushort height)
    {
        // SOI, APP0 (16 bytes), SOF0 com altura/largura.
        var d = new List<byte> { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 };
        d.AddRange(new byte[14]);
        d.AddRange([0xFF, 0xC0, 0x00, 0x11, 0x08, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 0x03]);
        d.AddRange(new byte[12]);
        return [.. d];
    }

    [Fact]
    public void Detects_png_dimensions()
    {
        var info = ImageInspector.Inspect(Png(800, 600));
        Assert.Equal(("image/png", ".png", 800, 600), (info!.ContentType, info.Extension, info.Width, info.Height));
    }

    [Fact]
    public void Detects_jpeg_dimensions_after_app_segment()
    {
        var info = ImageInspector.Inspect(Jpeg(1024, 768));
        Assert.Equal(("image/jpeg", 1024, 768), (info!.ContentType, info.Width, info.Height));
        Assert.True(ImageInspector.ExtensionMatches("foto.JPEG", info));
        Assert.False(ImageInspector.ExtensionMatches("foto.png", info));
    }

    [Fact]
    public void Rejects_unknown_content_and_absurd_dimensions()
    {
        Assert.Null(ImageInspector.Inspect("<svg xmlns='http://www.w3.org/2000/svg'></svg>"u8));
        Assert.Null(ImageInspector.Inspect("GIF89a................................"u8));
        Assert.Null(ImageInspector.Inspect(Png(0, 10)));
        Assert.Null(ImageInspector.Inspect(Png(50_000, 10)));
    }
}
