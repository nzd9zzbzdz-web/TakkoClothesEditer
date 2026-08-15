using CodeWalker.GameFiles;
using ImageMagick;
using TakkoClothesEditer.Helpers;
using TakkoClothesEditer.Models.Texture;

namespace TakkoClothesEditer.UnitTests.Helpers;

/// <summary>
/// Exercises the real image conversion pipeline: Magick.NET decodes the source, encodes DDS, and
/// CodeWalker wraps it into a YTD resource.
/// <para>
/// The golden-master build test deliberately uses .ytd fixtures, which the FiveM builder copies
/// through untouched - so none of this path was covered by anything. That matters because
/// Magick.NET is a native library doing all texture decoding for files users download from the
/// internet, and it gets version-bumped for security fixes.
/// </para>
/// </summary>
public class ImgHelperConversionTests
{
    [Theory]
    [InlineData(".png")]
    [InlineData(".jpg")]
    public void GetDDSBytes_ConvertsImageToLoadableYtd(string extension)
    {
        using var temp = new TestTempDirectory();
        var texture = MakeTexture(CreateTestImage(temp, extension, 256, 256));

        var ytdBytes = ImgHelper.GetDDSBytes(texture);

        var reloaded = LoadYtd(ytdBytes);
        Assert.Equal(256, reloaded.Width);
        Assert.Equal(256, reloaded.Height);
    }

    [Fact]
    public void GetDDSBytes_NamesTheEmbeddedTextureAfterItsBuildName()
    {
        // The name inside the YTD is what the game matches against the drawable, so a rename here
        // silently produces an untextured item rather than an error.
        using var temp = new TestTempDirectory();
        var texture = MakeTexture(CreateTestImage(temp, ".png", 128, 128));

        var reloaded = LoadYtd(ImgHelper.GetDDSBytes(texture));

        Assert.Equal(texture.GetBuildName(), reloaded.Name);
    }

    [Fact]
    public async Task Optimize_ResizesAndCompressesToRequestedDetails()
    {
        using var temp = new TestTempDirectory();
        var texture = MakeTexture(CreateTestImage(temp, ".png", 512, 512));
        texture.OptimizeDetails = new GTextureDetails
        {
            Width = 128,
            Height = 128,
            MipMapCount = ImgHelper.GetCorrectMipMapAmount(128, 128),
            Compression = "D3DFMT_DXT5"
        };

        var ytdBytes = await ImgHelper.Optimize(texture);

        Assert.NotNull(ytdBytes);
        var reloaded = LoadYtd(ytdBytes!);
        Assert.Equal(128, reloaded.Width);
        Assert.Equal(128, reloaded.Height);
        Assert.Equal(TextureFormat.D3DFMT_DXT5, reloaded.Format);
    }

    [Fact]
    public async Task Optimize_RoundsBlockCompressedSizesDownToMultiplesOfFour()
    {
        // DXT works on 4x4 blocks; a non-multiple-of-four dimension produces a corrupt texture.
        using var temp = new TestTempDirectory();
        var texture = MakeTexture(CreateTestImage(temp, ".png", 256, 256));
        texture.OptimizeDetails = new GTextureDetails
        {
            Width = 130,
            Height = 130,
            MipMapCount = 1,
            Compression = "D3DFMT_DXT1"
        };

        var ytdBytes = await ImgHelper.Optimize(texture);

        Assert.NotNull(ytdBytes);
        var reloaded = LoadYtd(ytdBytes!);
        Assert.Equal(128, reloaded.Width);
        Assert.Equal(128, reloaded.Height);
    }

    [Fact]
    public async Task Optimize_SkippingOptimizationStillProducesLoadableYtd()
    {
        // The build path takes this branch for non-.ytd sources that the user did not ask to
        // optimize: convert, but leave the dimensions and format alone.
        using var temp = new TestTempDirectory();
        var texture = MakeTexture(CreateTestImage(temp, ".png", 64, 64));

        var ytdBytes = await ImgHelper.Optimize(texture, shouldSkipOptimization: true);

        Assert.NotNull(ytdBytes);
        var reloaded = LoadYtd(ytdBytes!);
        Assert.Equal(64, reloaded.Width);
        Assert.Equal(64, reloaded.Height);
    }

    [Fact]
    public void GetDDSFileBytes_ProducesADdsMagickCanReadBack()
    {
        using var temp = new TestTempDirectory();
        var texture = MakeTexture(CreateTestImage(temp, ".png", 64, 64));

        var ddsBytes = ImgHelper.GetDDSFileBytes(texture);

        Assert.NotEmpty(ddsBytes);
        using var roundTripped = new MagickImage(ddsBytes);
        Assert.Equal(64u, roundTripped.Width);
        Assert.Equal(64u, roundTripped.Height);
    }

    [Fact]
    public void GetImage_ReadsBackAYtdProducedByTheTool()
    {
        // Closes the loop: the tool's own YTD output must be readable by its own loader, which is
        // what the texture list thumbnails and the 3D preview rely on.
        using var temp = new TestTempDirectory();
        var source = MakeTexture(CreateTestImage(temp, ".png", 128, 128));

        var ytdPath = Path.Combine(temp.Path, "generated.ytd");
        File.WriteAllBytes(ytdPath, ImgHelper.GetDDSBytes(source));

        using var image = ImgHelper.GetImage(ytdPath);

        Assert.NotNull(image);
        Assert.Equal(128u, image.Width);
        Assert.Equal(128u, image.Height);
    }

    [Fact]
    public void GetDDSFileBytes_RejectsUnsupportedExtensions()
    {
        using var temp = new TestTempDirectory();
        var path = Path.Combine(temp.Path, "model.ydd");
        File.WriteAllBytes(path, [1, 2, 3, 4]);

        Assert.Throws<NotSupportedException>(() => ImgHelper.GetDDSFileBytes(MakeTexture(path)));
    }

    private static string CreateTestImage(TestTempDirectory temp, string extension, uint width, uint height)
    {
        var path = Path.Combine(temp.Path, $"texture{extension}");

        // A flat colour compresses to almost nothing; a gradient keeps the DXT encoder honest.
        using var image = new MagickImage(MagickColors.CornflowerBlue, width, height);
        using var overlay = new MagickImage(MagickColors.Firebrick, width / 2, height);
        image.Composite(overlay, Gravity.East, CompositeOperator.Over);
        image.Write(path);

        return path;
    }

    private static GTexture MakeTexture(string path)
    {
        return new GTexture(
            Guid.NewGuid(),
            path,
            typeNumeric: 3,
            number: 0,
            txtNumber: 0,
            hasSkin: false,
            isProp: false);
    }

    private static CodeWalker.GameFiles.Texture LoadYtd(byte[] ytdBytes)
    {
        var ytd = new YtdFile();
        ytd.Load(ytdBytes);

        Assert.NotNull(ytd.TextureDict);
        var texture = Assert.Single(ytd.TextureDict.Textures.data_items);
        return texture;
    }
}
