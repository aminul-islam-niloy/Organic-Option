using OrganicOption.Application.ApplicationLogic.ProfileLogic;
using OrganicOption.Shared.Exceptions;
using Xunit;

namespace OrganicOption.UnitTests;

public class FileRulesTests
{
    private static MemoryStream Bytes(params byte[] head)
    {
        var data = new byte[64];
        head.CopyTo(data, 0);
        return new MemoryStream(data);
    }

    [Fact]
    public void Jpeg_png_and_webp_signatures_are_accepted_and_stream_is_rewound()
    {
        var jpeg = Bytes(0xFF, 0xD8, 0xFF, 0xE0);
        FileRules.EnsureImage("image/jpeg", jpeg);
        Assert.Equal(0, jpeg.Position);

        FileRules.EnsureImage("image/png", Bytes(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A));
        FileRules.EnsureImage("image/webp", Bytes((byte)'R', (byte)'I', (byte)'F', (byte)'F', 1, 2, 3, 4, (byte)'W', (byte)'E', (byte)'B', (byte)'P'));
    }

    [Fact]
    public void Renamed_non_image_is_rejected()
    {
        var pdf = Bytes((byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-');
        Assert.Throws<BadRequestException>(() => FileRules.EnsureImage("image/jpeg", pdf));
    }

    [Fact]
    public void Wrong_content_type_and_oversize_are_rejected()
    {
        Assert.Throws<BadRequestException>(() => FileRules.EnsureImage("image/gif", Bytes(0xFF, 0xD8, 0xFF)));
        var big = new MemoryStream(new byte[FileRules.MaxImageBytes + 1]);
        Assert.Throws<BadRequestException>(() => FileRules.EnsureImage("image/jpeg", big));
    }
}
