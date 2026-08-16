namespace TakkoClothesEditer.Tests.Wpf.Tests;

/// <summary>
/// Verifies the glossary is reachable and renders. It is a new non-modal window with its own
/// grouped-and-filtered item source that nothing else exercises.
/// </summary>
[Collection(FlaUiTestCollection.Name)]
public class GlossaryWindowTests : IClassFixture<UiTestFixture>
{
    private readonly UiTestFixture _fixture;

    public GlossaryWindowTests(UiTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public void Glossary_OpensFromTheHelpMenuAndShowsEntries()
    {
        using var app = _fixture.LaunchApplication();

        app.OpenMenuForTests("Help");
        app.ClickByName("Glossary");

        // The window confirms it opened; a known entry confirms the grouped list actually bound.
        Assert.NotNull(app.WaitForWindowByName("TakkoClothesEditer - Glossary"));
        Assert.NotNull(app.WaitForElementByName("Has Skin (_r vs _u)"));
    }
}
