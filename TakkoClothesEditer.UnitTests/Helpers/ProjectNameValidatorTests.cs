using TakkoClothesEditer.Helpers;

namespace TakkoClothesEditer.UnitTests.Helpers;

public class ProjectNameValidatorTests
{
    [Theory]
    [InlineData("mypack")]
    [InlineData("my_cool_pack")]
    [InlineData("pack2024")]
    [InlineData("abc")]
    [InlineData("___")]
    public void Validate_AcceptsNamesMatchingTheRule(string projectName)
    {
        Assert.Null(ProjectNameValidator.Validate(projectName));
        Assert.True(ProjectNameValidator.IsValid(projectName));
    }

    [Theory]
    // The regression this pins: all of these were accepted by the create/open dialog and then
    // rejected by the build window, after the project had already been created on disk.
    [InlineData("My Cool Pack")]
    [InlineData("MyPack")]
    [InlineData("my-pack")]
    [InlineData("my.pack")]
    [InlineData("päck")]
    // Length bounds.
    [InlineData("ab")]
    // Emptiness.
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Validate_RejectsNamesTheBuildWouldRefuse(string projectName)
    {
        Assert.NotNull(ProjectNameValidator.Validate(projectName));
        Assert.False(ProjectNameValidator.IsValid(projectName));
    }

    [Fact]
    public void Validate_RejectsOverlyLongNames()
    {
        var tooLong = new string('a', ProjectNameValidator.MaxLength + 1);

        Assert.True(ProjectNameValidator.IsValid(new string('a', ProjectNameValidator.MaxLength)));
        Assert.NotNull(ProjectNameValidator.Validate(tooLong));
    }

    [Theory]
    [InlineData("", "Project name cannot be empty")]
    [InlineData("ab", "at least")]
    [InlineData("My Pack", "lowercase")]
    public void Validate_ExplainsWhatIsWrong(string projectName, string expectedFragment)
    {
        Assert.Contains(expectedFragment, ProjectNameValidator.Validate(projectName));
    }

    [Theory]
    [InlineData("My Cool Pack", "my_cool_pack")]
    [InlineData("MyPack", "mypack")]
    [InlineData("my-pack", "my_pack")]
    [InlineData("mp_m_freemode_01_winter", "mp_m_freemode_01_winter")]
    // Runs of separators collapse rather than stacking up.
    [InlineData("my   cool -- pack", "my_cool_pack")]
    // Leading and trailing separators are trimmed.
    [InlineData("  pack  ", "pack")]
    [InlineData("--pack--", "pack")]
    public void Sanitize_ProducesAUsableSuggestion(string input, string expected)
    {
        var sanitized = ProjectNameValidator.Sanitize(input);

        Assert.Equal(expected, sanitized);
        Assert.True(ProjectNameValidator.IsValid(sanitized));
    }

    [Theory]
    // Nothing salvageable, so no suggestion is better than an invalid one.
    [InlineData("")]
    [InlineData(null)]
    [InlineData("!!!")]
    [InlineData("ab")]
    public void Sanitize_ReturnsEmptyWhenNothingUsableRemains(string input)
    {
        Assert.Equal(string.Empty, ProjectNameValidator.Sanitize(input));
    }

    [Fact]
    public void Sanitize_TruncatesToTheMaximumLength()
    {
        var sanitized = ProjectNameValidator.Sanitize(new string('a', ProjectNameValidator.MaxLength + 20));

        Assert.Equal(ProjectNameValidator.MaxLength, sanitized.Length);
        Assert.True(ProjectNameValidator.IsValid(sanitized));
    }

    [Fact]
    public void Sanitize_OutputAlwaysSatisfiesValidate()
    {
        // The two halves must agree: anything Sanitize hands back non-empty has to be accepted,
        // or the dialog would pre-fill a name its own confirm button refuses.
        string[] inputs =
        [
            "My Cool Pack", "WINTER 2024", "pack.v2", "a-b-c", "  spaced  out  ",
            "mp_m_freemode_01_shop", "Ünïcødé Pack", new string('x', 200)
        ];

        foreach (var input in inputs)
        {
            var sanitized = ProjectNameValidator.Sanitize(input);
            if (sanitized.Length > 0)
            {
                Assert.True(
                    ProjectNameValidator.IsValid(sanitized),
                    $"Sanitize('{input}') produced '{sanitized}', which Validate rejects.");
            }
        }
    }
}
