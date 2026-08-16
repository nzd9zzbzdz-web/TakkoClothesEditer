using TakkoClothesEditer.Helpers;
using static TakkoClothesEditer.Enums;

namespace TakkoClothesEditer.UnitTests.Helpers;

public class InstallInstructionsTests
{
    [Theory]
    [InlineData(BuildResourceType.FiveM)]
    [InlineData(BuildResourceType.AltV)]
    [InlineData(BuildResourceType.Singleplayer)]
    public void EveryTargetHasBothASummaryAndFullInstructions(BuildResourceType resourceType)
    {
        // A target with no guidance leaves the user exactly where they were before: holding a
        // folder with no idea where it goes.
        Assert.False(string.IsNullOrWhiteSpace(InstallInstructions.GetSummary(resourceType, "mypack")));
        Assert.False(string.IsNullOrWhiteSpace(InstallInstructions.GetFullText(resourceType, "mypack", false, 1)));
    }

    [Theory]
    [InlineData(BuildResourceType.FiveM)]
    [InlineData(BuildResourceType.AltV)]
    [InlineData(BuildResourceType.Singleplayer)]
    public void InstructionsUseTheActualProjectName(BuildResourceType resourceType)
    {
        // Generic placeholders force the reader to translate; the point is to be copy-pasteable.
        Assert.Contains("winter_pack", InstallInstructions.GetSummary(resourceType, "winter_pack"));
        Assert.Contains("winter_pack", InstallInstructions.GetFullText(resourceType, "winter_pack", false, 1));
    }

    [Fact]
    public void FiveMInstructionsGiveTheServerCfgLine()
    {
        var summary = InstallInstructions.GetSummary(BuildResourceType.FiveM, "winter_pack");

        Assert.Contains("ensure winter_pack", summary);
        Assert.Contains("resources", summary);
    }

    [Fact]
    public void AltVInstructionsPointAtServerToml()
    {
        var text = InstallInstructions.GetFullText(BuildResourceType.AltV, "winter_pack", false, 1);

        Assert.Contains("server.toml", text);
        Assert.Contains("resources", text);
        // alt:V must not be told to use FiveM's server.cfg.
        Assert.DoesNotContain("server.cfg", text);
    }

    [Fact]
    public void SingleplayerInstructionsInsistOnAModsFolder()
    {
        // Installing a DLC pack directly into the game files risks the installation and breaks
        // online play, so this warning is the most important line in the whole file.
        var text = InstallInstructions.GetFullText(BuildResourceType.Singleplayer, "winter_pack", false, 1);

        Assert.Contains("mods", text);
        Assert.Contains("dlcpacks", text);
        Assert.Contains("dlclist.xml", text);
        Assert.Contains("never directly into the game directory", text);
    }

    [Fact]
    public void SingleplayerInstructionsWarnAgainstUsingTheBuildOnAServer()
    {
        var text = InstallInstructions.GetFullText(BuildResourceType.Singleplayer, "winter_pack", false, 1);

        Assert.Contains("Do not use this build on FiveM or alt:V", text);
    }

    [Fact]
    public void SplitAddonBuildsExplainThatEveryFolderMustBeInstalled()
    {
        // Installing only the first of several split resources silently loses every drawable in
        // the others, which looks like the tool dropped them.
        var text = InstallInstructions.GetFullText(BuildResourceType.FiveM, "winter_pack", splitAddons: true, addonCount: 3);

        Assert.Contains("3 separate resources", text);
        Assert.Contains("winter_pack_01", text);
    }

    [Fact]
    public void SingleResourceBuildsDoNotMentionSplitting()
    {
        var text = InstallInstructions.GetFullText(BuildResourceType.FiveM, "winter_pack", splitAddons: false, addonCount: 1);

        Assert.DoesNotContain("separate resources", text);
    }

    [Fact]
    public void SplitFlagIsIgnoredWhenThereIsOnlyOneAddon()
    {
        // The build window allows the checkbox to remain set while a project has a single addon;
        // describing that as "1 separate resources" would be nonsense.
        var text = InstallInstructions.GetFullText(BuildResourceType.FiveM, "winter_pack", splitAddons: true, addonCount: 1);

        Assert.DoesNotContain("separate resources", text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void MissingProjectNameFallsBackToAPlaceholderRatherThanEmptyPaths(string projectName)
    {
        var text = InstallInstructions.GetFullText(BuildResourceType.FiveM, projectName, false, 1);

        Assert.Contains("your_project", text);
        Assert.DoesNotContain("ensure \n", text);
    }

    [Fact]
    public void FullTextIncludesTroubleshootingForTheCommonestFailures()
    {
        var text = InstallInstructions.GetFullText(BuildResourceType.FiveM, "winter_pack", false, 1);

        Assert.Contains("cache", text);
        Assert.Contains("untextured", text);
    }
}
