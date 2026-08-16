using TakkoClothesEditer.Constants;
using TakkoClothesEditer.Helpers;

namespace TakkoClothesEditer.UnitTests.Helpers;

public class GameTermsTests
{
    [Fact]
    public void EveryComponentTypeHasAFriendlyTerm()
    {
        // If a component slot is missing from the table it silently falls back to the raw
        // identifier, which is exactly the problem this is meant to solve.
        foreach (var componentName in EnumHelper.GetDrawableTypeList())
        {
            Assert.True(
                GameTerms.Find(componentName).HasValue,
                $"Component '{componentName}' has no friendly term.");
        }
    }

    [Fact]
    public void EveryPropTypeHasAFriendlyTerm()
    {
        foreach (var propName in EnumHelper.GetPropTypeList())
        {
            Assert.True(
                GameTerms.Find(propName).HasValue,
                $"Prop '{propName}' has no friendly term.");
        }
    }

    [Fact]
    public void EveryDrawableFlagHasAFriendlyTerm()
    {
        foreach (var flag in EnumHelper.GetFlags())
        {
            Assert.True(
                GameTerms.Find(flag.Text).HasValue,
                $"Flag '{flag.Text}' has no friendly term.");
        }
    }

    [Fact]
    public void EveryGenderHasAFriendlyTerm()
    {
        foreach (var gender in EnumHelper.GetSexTypeList())
        {
            Assert.True(
                GameTerms.Find(gender).HasValue,
                $"Gender '{gender}' has no friendly term.");
        }
    }

    [Theory]
    [InlineData("uppr", "Torso / Arms (uppr)")]
    [InlineData("jbib", "Top / Jacket (jbib)")]
    [InlineData("berd", "Mask / Face (berd)")]
    [InlineData("p_head", "Hat / Helmet (p_head)")]
    [InlineData("USE_PHYSICS_HAT_2", "Hat physics (USE_PHYSICS_HAT_2)")]
    public void GetLabel_KeepsTheRawIdentifierVisible(string raw, string expected)
    {
        // Experienced users navigate by the raw token, so it stays in the label rather than being
        // replaced by it.
        Assert.Equal(expected, GameTerms.GetLabel(raw));
        Assert.Contains(raw, GameTerms.GetLabel(raw));
    }

    [Theory]
    // Audio identifiers share the combo box control but are not in the table, so they must pass
    // through untouched rather than being mangled.
    [InlineData("cloth_default")]
    [InlineData("shoe_high_heels")]
    [InlineData("none")]
    [InlineData("")]
    public void GetLabel_PassesUnknownIdentifiersThroughUnchanged(string raw)
    {
        Assert.Equal(raw, GameTerms.GetLabel(raw));
        Assert.Equal(string.Empty, GameTerms.GetDescription(raw));
    }

    [Fact]
    public void GetLabel_HandlesNull()
    {
        Assert.Equal(string.Empty, GameTerms.GetLabel(null));
        Assert.Equal(string.Empty, GameTerms.GetDescription(null));
        Assert.Null(GameTerms.Find(null));
    }

    [Fact]
    public void LabelsNeverRoundTripBackIntoValues()
    {
        // The guard that matters most. Drawable types are converted back through Enum.Parse when
        // the user changes a drawable's type, and are matched against file names on import. If a
        // label were ever used as the value, both would break - so assert the label is NOT
        // parseable as the enum, proving the two are distinct.
        foreach (var componentName in EnumHelper.GetDrawableTypeList())
        {
            var label = GameTerms.GetLabel(componentName);

            Assert.NotEqual(componentName, label);
            Assert.Throws<ArgumentException>(() => EnumHelper.GetValue(label, isProp: false));

            // ...while the raw identifier still resolves exactly as before.
            Assert.Equal(componentName, EnumHelper.GetName(EnumHelper.GetValue(componentName, isProp: false), isProp: false));
        }
    }

    [Fact]
    public void DescriptionsAreNonEmptyAndDistinctFromLabels()
    {
        foreach (var componentName in EnumHelper.GetDrawableTypeList())
        {
            var description = GameTerms.GetDescription(componentName);

            Assert.False(string.IsNullOrWhiteSpace(description), $"Component '{componentName}' has an empty description.");
            Assert.NotEqual(GameTerms.GetLabel(componentName), description);
        }
    }
}
