using System.Collections.ObjectModel;
using TakkoClothesEditer.Helpers;
using TakkoClothesEditer.Models;
using TakkoClothesEditer.Models.Drawable;
using TakkoClothesEditer.Models.Texture;
using static TakkoClothesEditer.Enums;

namespace TakkoClothesEditer.UnitTests.Helpers;

/// <summary>
/// Covers the pre-build report.
/// </summary>
/// <remarks>
/// The checks themselves are not new - they are the same ones behind the warning icons in the
/// drawable list. What is under test is the aggregation: that everything reaches the report, that
/// severities are assigned in a way a user can act on, and that deliberate opt-outs are honoured.
/// </remarks>
public class BuildValidatorTests
{
    [Fact]
    public void Validate_ReportsNothingForAHealthyProject()
    {
        using var temp = new TestTempDirectory();
        var addon = MakeAddon(MakeDrawable(temp, "healthy", textureCount: 1));

        var report = BuildValidator.Validate([addon]);

        Assert.False(report.HasIssues);
        Assert.False(report.HasErrors);
        Assert.Equal("No problems found.", report.Summary);
    }

    [Fact]
    public void Validate_ReportsAMissingModelFileAsAnError()
    {
        // The build silently omits a file it cannot find, and the item is then simply absent in
        // game - which is very hard to attribute back to the tool.
        using var temp = new TestTempDirectory();
        var drawable = MakeDrawable(temp, "gone", textureCount: 1, createModelFile: false);

        var report = BuildValidator.Validate([MakeAddon(drawable)]);

        var issue = Assert.Single(report.Issues, i => i.Category == BuildValidator.MissingFilesCategory);
        Assert.Equal(BuildIssueSeverity.Error, issue.Severity);
        Assert.True(report.HasErrors);
    }

    [Fact]
    public void Validate_ReportsAMissingTextureFileAsAnError()
    {
        using var temp = new TestTempDirectory();
        var drawable = MakeDrawable(temp, "notex", textureCount: 1, createTextureFiles: false);

        var report = BuildValidator.Validate([MakeAddon(drawable)]);

        var issue = Assert.Single(report.Issues, i => i.Category == BuildValidator.MissingFilesCategory);
        Assert.Equal(BuildIssueSeverity.Error, issue.Severity);
        Assert.Contains("Texture", issue.Detail);
    }

    [Fact]
    public void Validate_ReportsADrawableWithNoTexturesAsAnError()
    {
        using var temp = new TestTempDirectory();
        var drawable = MakeDrawable(temp, "bare", textureCount: 0);

        var report = BuildValidator.Validate([MakeAddon(drawable)]);

        var issue = Assert.Single(report.Issues, i => i.Category == BuildValidator.NoTexturesCategory);
        Assert.Equal(BuildIssueSeverity.Error, issue.Severity);
    }

    [Fact]
    public void Validate_IgnoresReservedSlots()
    {
        // Reserved drawables are intentional placeholders that ship a stub model; reporting them
        // as missing content would make the report useless for anyone using the feature.
        //
        // Built as a normal drawable flagged reserved rather than via GDrawableReserved, whose
        // constructor resolves the reserved-asset path that only exists once the app has run its
        // first-time setup.
        using var temp = new TestTempDirectory();
        var reserved = MakeDrawable(temp, "reserved", textureCount: 0, createModelFile: false);
        reserved.IsReserved = true;

        var report = BuildValidator.Validate([MakeAddon(reserved)]);

        Assert.False(report.HasIssues);
    }

    [Fact]
    public void Validate_HonoursTheDrawablesIgnoreWarningsOptOut()
    {
        // Re-raising exactly what the user dismissed per-drawable would make the opt-out
        // pointless. Errors are not suppressed by it, only warnings.
        using var temp = new TestTempDirectory();
        var drawable = MakeDrawable(temp, "ignored", textureCount: 1);
        drawable.Details = new GDrawableDetails { HasHighHeelsWarning = true, Tooltip = "[High] Missing LOD model." };
        drawable.IgnoreWarnings = true;

        var report = BuildValidator.Validate([MakeAddon(drawable)]);

        Assert.DoesNotContain(report.Issues, i => i.Category == BuildValidator.HighHeelsCategory);
        Assert.DoesNotContain(report.Issues, i => i.Category == BuildValidator.ModelCategory);
    }

    [Fact]
    public void Validate_ReportsModelWarningsFromTheDrawableTooltip()
    {
        using var temp = new TestTempDirectory();
        var drawable = MakeDrawable(temp, "heavy", textureCount: 1);
        drawable.Details = new GDrawableDetails
        {
            Tooltip = "[High] Polygon count of 90000 exceeds the limit of 35000.\n[Med] Missing LOD model."
        };

        var report = BuildValidator.Validate([MakeAddon(drawable)]);

        var modelIssues = report.Issues.Where(i => i.Category == BuildValidator.ModelCategory).ToList();
        Assert.Equal(2, modelIssues.Count);
        Assert.All(modelIssues, issue => Assert.Equal(BuildIssueSeverity.Warning, issue.Severity));
    }

    [Fact]
    public void Validate_DoesNotDuplicateTheDrawableLevelTextureSummary()
    {
        // The tooltip carries a generic "Some textures have warnings" line. Textures are reported
        // individually with their own names, which is actionable; the summary line is not.
        using var temp = new TestTempDirectory();
        var drawable = MakeDrawable(temp, "dupe", textureCount: 1);
        drawable.Details = new GDrawableDetails
        {
            Tooltip = "Some textures have warnings. Check texture details."
        };

        var report = BuildValidator.Validate([MakeAddon(drawable)]);

        Assert.DoesNotContain(report.Issues, i => i.Detail.Contains("Some textures have warnings"));
    }

    [Fact]
    public void Validate_ReportsAnUnreadableDrawableAsAWarningNotAnError()
    {
        // An unreadable drawable is copied into the build unchanged and may work perfectly well;
        // it simply could not be introspected. Calling that an error would cry wolf.
        using var temp = new TestTempDirectory();
        var drawable = MakeDrawable(temp, "encrypted", textureCount: 1);
        drawable.IsEncrypted = true;

        var report = BuildValidator.Validate([MakeAddon(drawable)]);

        var issue = Assert.Single(report.Issues, i => i.Category == BuildValidator.UnreadableCategory);
        Assert.Equal(BuildIssueSeverity.Warning, issue.Severity);
        Assert.False(report.HasErrors);
    }

    [Fact]
    public void Validate_AttributesEachIssueToItsDrawableAndAddon()
    {
        // Without this the report says something is wrong but not where, which is no better than
        // the warning icons it replaces.
        using var temp = new TestTempDirectory();
        var drawable = MakeDrawable(temp, "located", textureCount: 0);
        var addon = MakeAddon(drawable);
        addon.Name = "Addon 2";

        var issue = Assert.Single(BuildValidator.Validate([addon]).Issues);

        Assert.Equal("Addon 2", issue.AddonName);
        Assert.Equal(drawable.Name, issue.DrawableName);
    }

    [Fact]
    public void Validate_HandlesEmptyAndNullInput()
    {
        Assert.False(BuildValidator.Validate(null).HasIssues);
        Assert.False(BuildValidator.Validate([]).HasIssues);
    }

    [Fact]
    public void Summary_CountsErrorsAndWarningsSeparately()
    {
        using var temp = new TestTempDirectory();

        var broken = MakeDrawable(temp, "broken", textureCount: 0);
        var unreadable = MakeDrawable(temp, "unreadable", textureCount: 1);
        unreadable.IsEncrypted = true;

        var report = BuildValidator.Validate([MakeAddon(broken, unreadable)]);

        Assert.Equal(1, report.ErrorCount);
        Assert.Equal(1, report.WarningCount);
        Assert.Contains("1 problem", report.Summary);
        Assert.Contains("1 warning", report.Summary);
    }

    private static Addon MakeAddon(params GDrawable[] drawables)
    {
        var addon = new Addon("Addon 1");
        foreach (var drawable in drawables)
        {
            addon.Drawables.Add(drawable);
        }
        return addon;
    }

    /// <summary>
    /// Bytes that start with the RSC7 resource magic.
    /// </summary>
    /// <remarks>
    /// The magic matters: the background .ydd loader classifies anything else as encrypted, which
    /// would make every fixture here report an "unreadable drawable" warning and drown out
    /// whatever the test was actually about. The rest of the content is still not a real resource,
    /// so parsing fails and Details stays null - which is what these tests want.
    /// </remarks>
    private static readonly byte[] UnparseableButNotEncrypted = [(byte)'R', (byte)'S', (byte)'C', (byte)'7', 0, 0, 0, 0];

    /// <summary>
    /// Builds a drawable on disk.
    /// </summary>
    /// <remarks>
    /// Files a test wants missing are never created rather than created and deleted: both the
    /// drawable and texture loaders read their file on a background thread as soon as the object
    /// is constructed, so deleting it afterwards races them and intermittently throws
    /// "used by another process". Not creating it is also closer to what the real failure looks
    /// like, since the file is normally gone before the project is reopened.
    /// </remarks>
    private static GDrawable MakeDrawable(
        TestTempDirectory temp,
        string name,
        int textureCount,
        bool createModelFile = true,
        bool createTextureFiles = true)
    {
        var drawablePath = temp.FilePath($"{name}.ydd");
        Directory.CreateDirectory(temp.Path);

        if (createModelFile)
        {
            File.WriteAllBytes(drawablePath, UnparseableButNotEncrypted);
        }

        var textures = new ObservableCollection<GTexture>();
        for (var i = 0; i < textureCount; i++)
        {
            var texturePath = temp.FilePath($"{name}_{i}.ytd");
            if (createTextureFiles)
            {
                File.WriteAllBytes(texturePath, UnparseableButNotEncrypted);
            }

            textures.Add(new GTexture(Guid.NewGuid(), texturePath, 3, 0, i, false, false));
        }

        return new GDrawable(Guid.NewGuid(), drawablePath, SexType.male, false, 3, 0, false, textures);
    }
}
