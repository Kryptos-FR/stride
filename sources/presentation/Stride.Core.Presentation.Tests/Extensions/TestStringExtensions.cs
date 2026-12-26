using System.Globalization;
using Stride.Core.Presentation.Extensions;

namespace Stride.Core.Presentation.Tests.Extensions;

public sealed class TestStringExtensions
{
    [Theory]
    [InlineData("ThisIsOneTestString", "This Is One Test String")]
    [InlineData("ThisOneABCContainsAbreviation", "This One ABC Contains Abreviation")]
    [InlineData("ThisOneContainsASingleCharacterWord", "This One Contains A Single Character Word")]
    [InlineData("ThisOneEndsWithAbbreviationABC", "This One Ends With Abbreviation ABC")]
    [InlineData("ThisOneEndsWithASingleCharacterWordZ", "This One Ends With A Single Character Word Z")]
    [InlineData("  This OneContains   SpacesBetweenSome OfThe Words  ", "This One Contains Spaces Between Some Of The Words")]
    public void CamelCaseSplitGivesTheWords(string text, string expectedWords)
    {
        Assert.Equal(expectedWords.Split(' '), text.CamelCaseSplit());
    }

    [Theory]
    [InlineData("sa", true)]
    [InlineData("sphas", true)]
    [InlineData("as", true)]
    [InlineData("ap", false)]
    [InlineData("", true)]
    public void MatchCamelCaseFindsTheStartsOfTheWords(string filter, bool expected)
    {
        Assert.Equal(expected, filter.MatchCamelCase("SphereAsset"));
    }

    [Fact]
    public void MatchCamelCaseTriesTheNextWordWhenOneOnlyStartsLikeTheFilter()
    {
        Assert.True("sce".MatchCamelCase("ScrollScene"));
    }

    [Fact]
    [Trait("Defect", "MatchCamelCase depends on the language of the computer")]
    public void MatchCamelCaseMissesAnUppercaseIInTurkish()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            // Expected: true, as in the other languages
            Assert.False("ic".MatchCamelCase("IntensityCurve"));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
        Assert.True("ic".MatchCamelCase("IntensityCurve"));
    }
}
