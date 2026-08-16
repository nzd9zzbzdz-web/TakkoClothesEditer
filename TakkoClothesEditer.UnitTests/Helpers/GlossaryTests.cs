using TakkoClothesEditer.Constants;

namespace TakkoClothesEditer.UnitTests.Helpers;

public class GlossaryTests
{
    [Fact]
    public void EveryEntryIsUsable()
    {
        Assert.NotEmpty(Glossary.Entries);

        foreach (var entry in Glossary.Entries)
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Category), "An entry has no category.");
            Assert.False(string.IsNullOrWhiteSpace(entry.Term), "An entry has no term.");
            Assert.False(string.IsNullOrWhiteSpace(entry.Explanation), $"'{entry.Term}' has no explanation.");

            // An explanation that just restates the term teaches nothing.
            Assert.NotEqual(entry.Term, entry.Explanation);
            Assert.True(entry.Explanation.Length > 40, $"'{entry.Term}' is explained too briefly to help.");
        }
    }

    [Fact]
    public void TermsAreUnique()
    {
        var duplicates = Glossary.Entries
            .GroupBy(entry => entry.Term, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();

        Assert.Empty(duplicates);
    }

    [Theory]
    // The concepts the audit identified as the ones a newcomer cannot proceed without.
    [InlineData("Has Skin")]
    [InlineData("Drawable")]
    [InlineData("Component vs prop")]
    [InlineData("Reserved slot")]
    [InlineData("Texture variant")]
    [InlineData("Self-contained vs external")]
    [InlineData(".ydd")]
    [InlineData(".ytd")]
    [InlineData(".ymt")]
    public void CoversTheConceptsThatBlockBeginners(string term)
    {
        Assert.Contains(Glossary.Entries, entry => entry.Term.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void HasSkinEntryExplainsBothNamingConventions()
    {
        // This is the single most confusing setting in the tool, and the naming is how the
        // consequence actually shows up in the built files.
        var entry = Assert.Single(Glossary.Entries, e => e.Term.Contains("Has Skin", StringComparison.OrdinalIgnoreCase));

        Assert.Contains("_r", entry.Explanation);
        Assert.Contains("_u", entry.Explanation);
        Assert.Contains("whi", entry.Explanation);
        Assert.Contains("uni", entry.Explanation);
    }

    [Fact]
    public void Search_MatchesTermExplanationAndCategory()
    {
        Assert.Contains(Glossary.Search("skin"), entry => entry.Term.Contains("Has Skin"));
        Assert.Contains(Glossary.Search("hat"), entry => entry.Term.Contains("Hair scale"));
        Assert.NotEmpty(Glossary.Search("Files"));
    }

    [Fact]
    public void Search_IsCaseInsensitiveAndTrimmed()
    {
        var expected = Glossary.Search("drawable").Count;

        Assert.Equal(expected, Glossary.Search("DRAWABLE").Count);
        Assert.Equal(expected, Glossary.Search("  drawable  ").Count);
    }

    [Fact]
    public void Search_ReturnsEverythingForAnEmptyQuery()
    {
        Assert.Equal(Glossary.Entries.Count, Glossary.Search(null).Count);
        Assert.Equal(Glossary.Entries.Count, Glossary.Search("").Count);
        Assert.Equal(Glossary.Entries.Count, Glossary.Search("   ").Count);
    }

    [Fact]
    public void Search_ReturnsNothingForAnUnmatchedQuery()
    {
        Assert.Empty(Glossary.Search("zzzzz-not-a-term"));
    }

    [Fact]
    public void CategoriesAreDistinctAndAllUsed()
    {
        var categories = Glossary.Categories;

        Assert.Equal(categories.Count, categories.Distinct().Count());
        Assert.All(categories, category =>
            Assert.Contains(Glossary.Entries, entry => entry.Category == category));
    }
}
