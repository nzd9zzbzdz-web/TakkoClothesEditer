using TakkoClothesEditer.Helpers;

namespace TakkoClothesEditer.UnitTests.Helpers;

public class FileHelperSkinSuffixTests
{
    [Theory]
    // The real convention: an explicit _r suffix.
    [InlineData("uppr_000_r.ydd")]
    [InlineData("jbib_012_r.ydd")]
    [InlineData("mp_m_freemode_01_mypack^uppr_003_r.ydd")]
    [InlineData(@"C:\assets\male\uppr_000_r.ydd")]
    // Case is not significant in file names on Windows.
    [InlineData("uppr_000_R.YDD")]
    public void HasSkinSuffix_DetectsSkinAwareDrawables(string filePath)
    {
        Assert.True(FileHelper.HasSkinSuffix(filePath));
    }

    [Theory]
    // The regression this pins: names that merely end in the letter r. The old check looked at
    // the final character only, so all of these were silently imported as skin-aware, which
    // renames their textures uni -> whi and flips the propMask in the generated .ymt.
    [InlineData("sweater.ydd")]
    [InlineData("blazer.ydd")]
    [InlineData("jumper.ydd")]
    [InlineData("bomber.ydd")]
    [InlineData("uppr_000_leather.ydd")]
    // The explicit non-skin suffix.
    [InlineData("uppr_000_u.ydd")]
    [InlineData("p_head_000.ydd")]
    // Degenerate inputs that must not throw. The old indexer threw on an empty name.
    [InlineData("")]
    [InlineData(null)]
    [InlineData(".ydd")]
    [InlineData("r")]
    public void HasSkinSuffix_RejectsEverythingElse(string filePath)
    {
        Assert.False(FileHelper.HasSkinSuffix(filePath));
    }

    [Fact]
    public void HasSkinSuffix_RequiresTheUnderscoreSeparator()
    {
        // "_r" is a suffix in its own right, not just a trailing r.
        Assert.True(FileHelper.HasSkinSuffix("uppr_000_r.ydd"));
        Assert.False(FileHelper.HasSkinSuffix("uppr_000r.ydd"));
    }
}
