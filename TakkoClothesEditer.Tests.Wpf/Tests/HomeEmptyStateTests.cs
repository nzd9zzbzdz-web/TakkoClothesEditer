namespace TakkoClothesEditer.Tests.Wpf.Tests;

/// <summary>
/// Home-screen assertions that are only true on a genuinely fresh install.
/// <para>
/// These cannot live alongside <see cref="HomeMenuTests"/>: that class shares one application
/// instance across its tests, and several of them create real projects, which populates the
/// recent-projects list in the running app. The empty-state placeholder therefore passed or
/// failed purely on test execution order. <see cref="UiTestFixture"/> launches a dedicated app
/// with clean settings, which is what an empty-state assertion actually needs.
/// </para>
/// </summary>
[Collection(FlaUiTestCollection.Name)]
public class HomeEmptyStateTests : IClassFixture<UiTestFixture>
{
    private readonly UiTestFixture _fixture;

    public HomeEmptyStateTests(UiTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public void HomeScreen_ShowsNoRecentProjectsPlaceholderWhenNoneExist()
    {
        using var app = _fixture.LaunchApplication();

        Assert.NotNull(app.WaitForElementByName("No recent projects"));
    }
}
