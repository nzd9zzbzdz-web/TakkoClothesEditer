namespace TakkoClothesEditer.Tests.Wpf.Tests;

[Collection(FlaUiTestCollection.Name)]
public class HomeMenuTests : IClassFixture<SharedAppFixture>
{
    private const string DialogWindowTitle = "Project Setup";

    private readonly SharedAppFixture _fixture;

    public HomeMenuTests(SharedAppFixture fixture)
    {
        _fixture = fixture;
        _fixture.ResetToHome();
    }

    [Fact]
    public void HomeScreen_ShowsActions()
    {
        Assert.NotNull(_fixture.App.WaitForElementByName("Create new project"));
        Assert.NotNull(_fixture.App.WaitForElementByName("Import project"));
        Assert.NotNull(_fixture.App.WaitForElementByName("Open addon"));
        Assert.NotNull(_fixture.App.WaitForElementByName("Open save"));

        Assert.NotNull(_fixture.App.WaitForElementByName("Project"));
        Assert.NotNull(_fixture.App.WaitForElementByName("Settings"));
        Assert.NotNull(_fixture.App.WaitForElementByName("View"));

        // The status bar used to carry the upstream project's Discord invite, source link and
        // donation link. Those are that project's channels, so only the attribution link that
        // GPLv3 expects us to keep remains.
        Assert.NotNull(_fixture.App.WaitForElementByName("Based on grzyClothTool (GPLv3)"));
    }

    [Fact]
    public void CreateNewProject_OpensSetupDialog()
    {
        _fixture.App.BeginInvokeByAutomationId("Create new project");

        var dialog = _fixture.App.WaitForWindowByName(DialogWindowTitle);
        Assert.NotNull(dialog);
    }

    [Fact]
    public void CreateNewProject_ConfirmButtonDisabledWithNoName()
    {
        _fixture.App.BeginInvokeByAutomationId("Create new project");
        _fixture.App.WaitForWindowByName(DialogWindowTitle);

        var confirmButton = _fixture.App.WaitForElementByAutomationId("ConfirmButton");
        Assert.False(confirmButton.Properties.IsEnabled.ValueOrDefault);
    }

    [Fact]
    public void CreateNewProject_ConfirmButtonEnabledAfterTypingName()
    {
        _fixture.App.BeginInvokeByAutomationId("Create new project");
        _fixture.App.WaitForWindowByName(DialogWindowTitle);

        _fixture.App.TypeTextByAutomationId("ProjectNameTextBox", "test_project");

        var confirmButton = _fixture.App.WaitForElementByAutomationId("ConfirmButton");
        Assert.True(confirmButton.Properties.IsEnabled.ValueOrDefault);
    }

    [Fact]
    public void CreateNewProject_ConfirmButtonStaysDisabledForANameTheBuildWouldReject()
    {
        // The create dialog used to accept any name that was legal as a folder, while the build
        // window separately demanded lowercase letters, digits and underscores. A project could
        // be created as "My Cool Pack" and only rejected later, at build time, with no way to
        // rename it. Both now share one rule, enforced at the point of entry.
        _fixture.App.BeginInvokeByAutomationId("Create new project");
        _fixture.App.WaitForWindowByName(DialogWindowTitle);

        _fixture.App.TypeTextByAutomationId("ProjectNameTextBox", "My Cool Pack");

        var confirmButton = _fixture.App.WaitForElementByAutomationId("ConfirmButton");
        Assert.False(confirmButton.Properties.IsEnabled.ValueOrDefault);
    }

    [Fact]
    public void CreateNewProject_CancelClosesDialogWithoutNavigating()
    {
        _fixture.App.BeginInvokeByAutomationId("Create new project");
        _fixture.App.WaitForWindowByName(DialogWindowTitle);

        _fixture.App.ClickByName("Cancel");

        Assert.NotNull(_fixture.App.WaitForElementByName("Create new project"));
    }

    [Fact]
    public void CreateNewProject_CompletesAndNavigatesToProjectView()
    {
        _fixture.App.BeginInvokeByAutomationId("Create new project");
        _fixture.App.WaitForWindowByName(DialogWindowTitle);

        _fixture.App.TypeTextByAutomationId("ProjectNameTextBox", UniqueProjectName("my_new_project"));
        _fixture.App.ClickByName("Create");

        Assert.NotNull(_fixture.App.WaitForElementByName("ADD DRAWABLES"));
    }

    [Fact]
    public void CreateNewProject_ExternalType_CompletesAndNavigatesToProjectView()
    {
        _fixture.App.BeginInvokeByAutomationId("Create new project");
        _fixture.App.WaitForWindowByName(DialogWindowTitle);

        _fixture.App.TypeTextByAutomationId("ProjectNameTextBox", UniqueProjectName("my_external_project"));

        FlaUiTestApplication.InvokeElement(_fixture.App.WaitForElementByName("External"));

        _fixture.App.ClickByName("Create");

        Assert.NotNull(_fixture.App.WaitForElementByName("ADD DRAWABLES"));
    }

    [Fact]
    public void AddDrawables_OpensDrawableFileDialogFromProjectView()
    {
        _fixture.App.BeginInvokeByAutomationId("Create new project");
        _fixture.App.WaitForWindowByName(DialogWindowTitle);
        _fixture.App.TypeTextByAutomationId("ProjectNameTextBox", UniqueProjectName("drawable_dialog_project"));
        _fixture.App.ClickByName("Create");
        Assert.NotNull(_fixture.App.WaitForElementByName("ADD DRAWABLES"));

        _fixture.App.BeginInvokeByAutomationId("ADD DRAWABLES");

        var dialog = _fixture.App.WaitForWindowByName("Select drawable files");
        Assert.NotNull(dialog);
        dialog.Close();
    }

    /// <summary>
    /// Builds a unique but valid project name.
    /// </summary>
    /// <remarks>
    /// Project names are limited to 50 characters and to lowercase letters, digits and
    /// underscores, because the name becomes the dlcName inside the generated .meta and .ymt. A
    /// full 32-character GUID would push the longer prefixes here past that limit, so only the
    /// first 8 are used - still ample for uniqueness within a test run.
    /// </remarks>
    private static string UniqueProjectName(string prefix)
    {
        return $"{prefix}_{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 9, 50)];
    }
}
