using System.Text.Json;
using TakkoClothesEditer.Helpers;
using TakkoClothesEditer.Models;

namespace TakkoClothesEditer.UnitTests.Helpers;

public class SaveHelperSchemaVersionTests
{
    [Fact]
    public void LegacySaveFileWithoutSchemaVersion_DeserializesAsLegacyVersion()
    {
        // Every save file written before versioning existed looks like this: no SchemaVersion
        // member at all. It must be distinguishable from a current-schema file, which is why
        // AddonManager.SchemaVersion deliberately defaults to LegacySchemaVersion instead of
        // CurrentSchemaVersion - a property initializer would run before the JSON is applied
        // and make the two cases identical.
        const string legacyJson = """
            {"ProjectName":"legacy-project","IsExternalProject":false,"Groups":[],"Tags":[],"Addons":[]}
            """;

        var restored = JsonSerializer.Deserialize<AddonManager>(legacyJson, SaveHelper.SerializerOptions);

        Assert.NotNull(restored);
        Assert.Equal(SaveHelper.LegacySchemaVersion, restored.SchemaVersion);
        Assert.Equal("legacy-project", restored.ProjectName);
    }

    [Fact]
    public void SaveFileWithSchemaVersion_RoundTripsTheVersion()
    {
        var json = $$"""
            {"SchemaVersion":{{SaveHelper.CurrentSchemaVersion}},"ProjectName":"versioned","Groups":[],"Tags":[],"Addons":[]}
            """;

        var restored = JsonSerializer.Deserialize<AddonManager>(json, SaveHelper.SerializerOptions);

        Assert.NotNull(restored);
        Assert.Equal(SaveHelper.CurrentSchemaVersion, restored.SchemaVersion);
    }

    [Fact]
    public void SerializedManager_IncludesSchemaVersionMember()
    {
        // The member has to be present in the written JSON for future builds to branch on,
        // even though its value is stamped by the save path rather than the initializer.
        var manager = new AddonManager { ProjectName = "p", SchemaVersion = SaveHelper.CurrentSchemaVersion };

        var json = JsonSerializer.Serialize(manager, SaveHelper.SerializerOptions);

        using var document = JsonDocument.Parse(json);
        Assert.True(document.RootElement.TryGetProperty(nameof(AddonManager.SchemaVersion), out var version));
        Assert.Equal(SaveHelper.CurrentSchemaVersion, version.GetInt32());
    }

    [Theory]
    [InlineData(SaveHelper.LegacySchemaVersion, SaveHelper.SaveCompatibility.Upgradable)]
    [InlineData(SaveHelper.CurrentSchemaVersion, SaveHelper.SaveCompatibility.Current)]
    [InlineData(SaveHelper.CurrentSchemaVersion + 1, SaveHelper.SaveCompatibility.TooNew)]
    [InlineData(SaveHelper.CurrentSchemaVersion + 99, SaveHelper.SaveCompatibility.TooNew)]
    public void GetSaveCompatibility_ClassifiesVersionsRelativeToThisBuild(
        int fileSchemaVersion,
        SaveHelper.SaveCompatibility expected)
    {
        Assert.Equal(expected, SaveHelper.GetSaveCompatibility(fileSchemaVersion));
    }

    [Fact]
    public async Task LoadSaveFileAsync_RejectsSaveFromNewerBuildWithoutFallingBackToBackups()
    {
        using var temp = new TestTempDirectory();
        var projectFolder = temp.FilePath("Project");
        Directory.CreateDirectory(projectFolder);

        var savePath = Path.Combine(projectFolder, SaveHelper.AutoSaveFileName);
        File.WriteAllText(savePath, $$"""
            {"SchemaVersion":{{SaveHelper.CurrentSchemaVersion + 1}},"ProjectName":"from-the-future","Groups":[],"Tags":[],"Addons":[]}
            """);

        // A backup exists and is perfectly readable. It must NOT be silently substituted:
        // the file is not corrupt, it is newer, and quietly loading older data would be worse
        // than failing.
        var backupFolder = Path.Combine(projectFolder, "save-backups");
        Directory.CreateDirectory(backupFolder);
        File.WriteAllText(
            Path.Combine(backupFolder, "autosave.20260101-120000-000.json"),
            """{"ProjectName":"older-backup","Groups":[],"Tags":[],"Addons":[]}""");

        var ex = await Assert.ThrowsAsync<SaveFileVersionException>(
            () => SaveHelper.LoadSaveFileAsync(savePath));

        Assert.Equal(SaveHelper.CurrentSchemaVersion + 1, ex.FileSchemaVersion);
        Assert.Equal(SaveHelper.CurrentSchemaVersion, ex.SupportedSchemaVersion);
    }
}
