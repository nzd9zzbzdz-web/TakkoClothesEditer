using TakkoClothesEditer.Helpers;

namespace TakkoClothesEditer.UnitTests.Helpers;

public class ObfuscationHelperTests
{
    [Fact]
    public void HashString_ReturnsUppercaseSha256Hash()
    {
        // Deliberately a fixed, application-independent input. This previously hashed the
        // product name, which meant renaming the product silently invalidated the expected
        // digest even though the hashing behaviour under test had not changed at all.
        var hash = ObfuscationHelper.HashString("hello");

        Assert.Equal("2CF24DBA5FB0A30E26E83B2AC5B9E29E1B161E5C1FA7425E73043362938B9824", hash);
    }

    [Fact]
    public async Task XORFile_ObfuscatesAndCanRoundTripFileContent()
    {
        using var temp = new TestTempDirectory();
        var sourcePath = temp.FilePath("source.bin");
        var obfuscatedPath = temp.FilePath("obfuscated.bin");
        var restoredPath = temp.FilePath("restored.bin");
        var originalBytes = Enumerable.Range(0, 512).Select(i => (byte)(i % 256)).ToArray();
        await File.WriteAllBytesAsync(sourcePath, originalBytes);

        await ObfuscationHelper.XORFile(sourcePath, obfuscatedPath);
        await ObfuscationHelper.XORFile(obfuscatedPath, restoredPath);

        Assert.NotEqual(originalBytes, await File.ReadAllBytesAsync(obfuscatedPath));
        Assert.Equal(originalBytes, await File.ReadAllBytesAsync(restoredPath));
    }
}
