using System.Xml.Linq;

namespace Thornwick.Tests;

/// <summary>
/// The template "Top-down town (Tessera)" is made from this folder, and a game made from it has nothing of Tessera's
/// repository around it.
/// </summary>
public sealed class TemplateSourceTests
{
    private static string Sample { get; } = Path.GetDirectoryName(SampleFiles.Game)!;

    [Theory]
    [InlineData("Thornwick.Game", "net10.0")]
    [InlineData("Thornwick.Linux", "net10.0")]
    [InlineData("Thornwick.Windows", "net10.0-windows")]
    public void The_game_s_projects_state_their_own_settings(string project, string targetFramework)
    {
        var properties = XDocument.Load(Path.Combine(Sample, project, project + ".csproj")).Descendants("PropertyGroup").Elements()
            .ToDictionary(property => property.Name.LocalName, property => property.Value);

        Assert.Equal(targetFramework, properties.GetValueOrDefault("TargetFramework"));
        Assert.Equal("latest", properties.GetValueOrDefault("LangVersion"));
        Assert.Equal("enable", properties.GetValueOrDefault("Nullable"));
        Assert.Equal("enable", properties.GetValueOrDefault("ImplicitUsings"));
    }

    [Fact]
    public void The_game_has_its_template_description()
    {
        var file = Path.Combine(Sample, "Thornwick.sdtpl");
        Assert.True(File.Exists(file), $"{file} does not exist.");
        var template = new TemplateFile(file);

        Assert.Equal("!TemplateSample", template.Tag);
        Assert.Equal("Top-down town (Tessera)", template.Value("Name"));
        Assert.True(Guid.TryParse(template.Value("Id"), out _));
        Assert.False(string.IsNullOrWhiteSpace(template.Value("Description")));
        // Without a group, it shows in Other: Stride's groups hold Stride's own templates
        Assert.Null(template.Value("Group"));
        Assert.NotEmpty(template.List("Screenshots"));
        Assert.All(template.List("Screenshots"), screenshot => Assert.True(File.Exists(Path.Combine(Sample, screenshot)), $"{screenshot} does not exist."));
    }

    [Theory]
    [InlineData("Thornwick.Tests")]
    [InlineData("tools/")]
    [InlineData("Directory.Build")]
    [InlineData("TesseraStrideVersion")]
    [InlineData("../")]
    public void The_game_s_readme_names_nothing_of_the_repository(string text)
        => Assert.DoesNotContain(text, File.ReadAllText(Path.Combine(Sample, "README.md")));

    // The licence of the code, where NuGet finds Tessera, and what was tried
    [Theory]
    [InlineData("MIT license")]
    [InlineData("NuGet source")]
    [InlineData("made and played on Linux")]
    public void The_game_s_readme_says_what_its_owner_must_know(string text)
        => Assert.Contains(text, File.ReadAllText(Path.Combine(Sample, "README.md")));
}
