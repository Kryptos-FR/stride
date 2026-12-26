using ColorRise.Tessera.Assets;
using Stride.Core.Assets;
using Stride.Core.IO;
using Stride.Core.Serialization;

namespace Thornwick.Tests;

/// <summary>
/// The asset packs of Tessera's template package (<c>templates/packs</c>): the game's art, with asset ids and folders of its
/// own, so that a pack goes in any game, one made from Thornwick too.
/// </summary>
public sealed class PackTests
{
    // A file of a pack and the game's file it is a copy of, both without the folders all of them share
    private static readonly Dictionary<string, (string Pack, string Game)[]> Assets = new()
    {
        ["TinyTown"] = [("TinyTown/Town.sdtileset", "Tiles/Town.sdtileset")],
        ["People"] =
        [
            ("Townspeople/People.sdtileset", "Tiles/People.sdtileset"),
            ("Townspeople/Hero.sdflipbook", "Flipbooks/Hero.sdflipbook"),
            ("Townspeople/Villager1.sdflipbook", "Flipbooks/Villager1.sdflipbook"),
            ("Townspeople/Villager2.sdflipbook", "Flipbooks/Villager2.sdflipbook"),
            ("Townspeople/Villager3.sdflipbook", "Flipbooks/Villager3.sdflipbook"),
        ],
    };

    private static readonly Dictionary<string, (string Pack, string Game)[]> Resources = new()
    {
        ["TinyTown"] =
        [
            ("TinyTown/tilemap_packed.png", "Kenney/TinyTown/tilemap_packed.png"),
            ("TinyTown/water.png", "Kenney/TinyTown/water.png"),
            ("TinyTown/License.txt", "Kenney/TinyTown/License.txt"),
        ],
        ["People"] =
        [
            ("Townspeople/people.png", "Kenney/RpgUrbanPack/people.png"),
            ("Townspeople/License.txt", "Kenney/RpgUrbanPack/License.txt"),
        ],
    };

    public static TheoryData<string> Packs => new(Assets.Keys);

    // templates/packs of Tessera, from sample/Thornwick/Thornwick.Game
    private static string Folder(string pack) => Path.GetFullPath(Path.Combine(SampleFiles.Game, "..", "..", "..", "templates", "packs", pack));

    [Theory]
    [MemberData(nameof(Packs))]
    public void A_pack_has_assets_resources_and_its_description(string pack)
    {
        Assert.True(Directory.Exists(Folder(pack)), $"{Folder(pack)} does not exist.");
        Assert.Equal(new[] { "Assets", "Resources", pack + ".sdtpl" }.Order(StringComparer.Ordinal), Directory.GetFileSystemEntries(Folder(pack)).Select(Path.GetFileName).Order(StringComparer.Ordinal));

        var template = new TemplateFile(Path.Combine(Folder(pack), pack + ".sdtpl"));
        Assert.Equal("!TemplateAssetPack", template.Tag);
        Assert.True(Guid.TryParse(template.Value("Id"), out _));
        Assert.Equal("AssetPacks", template.Value("Group"));
        Assert.Equal(["ColorRise.Tessera"], template.List("Requires"));
    }

    // Without them the game draws nothing, and says nothing
    [Theory]
    [MemberData(nameof(Packs))]
    public void A_pack_says_that_a_game_draws_it_with_Tessera_s_render_features(string pack)
        => Assert.Contains("Add package features", new TemplateFile(Path.Combine(Folder(pack), pack + ".sdtpl")).Value("Description"));

    [Fact]
    public void The_package_s_readme_says_how_a_game_draws_a_pack()
        => Assert.Contains("*Add package features*", File.ReadAllText(Path.Combine(Folder("People"), "..", "..", "ColorRise.Tessera.Templates", "README.md")));

    [Theory]
    [MemberData(nameof(Packs))]
    public void A_pack_s_assets_load_and_find_their_pictures(string pack)
    {
        var assets = Load(pack);
        var tileSets = assets.Values.OfType<TileSetAsset>().ToDictionary(tileSet => tileSet.Id);

        Assert.Equal(Assets[pack].Select(file => file.Pack).Order(StringComparer.Ordinal), assets.Keys.Order(StringComparer.Ordinal));
        Assert.Single(tileSets);
        foreach (var (file, asset) in assets)
        {
            if (asset is TileSetAsset tileSet)
            {
                var resources = Path.Combine(Folder(pack), "Resources") + Path.DirectorySeparatorChar;
                foreach (var source in tileSet.Sources)
                {
                    var image = Path.GetFullPath(UPath.Combine(new UFile(Path.Combine(Folder(pack), "Assets", file)).GetParent(),
                        Assert.IsType<GridTileSetSource>(source).Image!).ToOSPath());
                    Assert.StartsWith(resources, image, StringComparison.Ordinal);
                    Assert.True(File.Exists(image), $"{image} does not exist.");
                }
            }
            else
            {
                var reference = AttachedReferenceManager.GetAttachedReference(Assert.IsType<FlipbookAsset>(asset).TileSet!);
                Assert.Contains(reference!.Id, tileSets);
                Assert.Equal("Townspeople/People", reference.Url);
            }
        }
    }

    [Fact]
    public void A_pack_s_ids_are_its_own()
    {
        var game = Directory.GetFiles(Path.Combine(SampleFiles.Game, "Assets"), "*.sd*", SearchOption.AllDirectories)
            .Select(file => AssetFileSerializer.Load<Asset>(file).Asset.Id);
        var ids = Assets.Keys.SelectMany(pack => Load(pack).Values).Select(asset => asset.Id).Concat(game).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Packs))]
    public void A_pack_is_a_copy_of_the_game_s_art(string pack)
    {
        foreach (var (copy, original) in Assets[pack])
        {
            var (packFile, gameFile) = (Path.Combine(Folder(pack), "Assets", copy), Path.Combine(SampleFiles.Game, "Assets", original));
            var text = File.ReadAllText(packFile).Replace($"Id: {IdOf(packFile)}", $"Id: {IdOf(gameFile)}", StringComparison.Ordinal);
            foreach (var (picture, gamePicture) in Resources[pack])
            {
                text = text.Replace("Resources/" + picture, "Resources/" + gamePicture, StringComparison.Ordinal);
            }
            if (pack == "People")
            {
                text = text.Replace($"{IdOf(Path.Combine(Folder(pack), "Assets", "Townspeople", "People.sdtileset"))}:Townspeople/People",
                    $"{IdOf(SampleFiles.Asset("Tiles/People", ".sdtileset"))}:Tiles/People", StringComparison.Ordinal);
            }
            Assert.Equal(File.ReadAllLines(gameFile), text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n'));
        }
        foreach (var (copy, original) in Resources[pack])
        {
            Assert.Equal(File.ReadAllBytes(SampleFiles.Resource(original)), File.ReadAllBytes(Path.Combine(Folder(pack), "Resources", copy)));
        }
    }

    [Theory]
    [MemberData(nameof(Packs))]
    public void A_pack_s_art_comes_with_its_licence(string pack)
        => Assert.All(Directory.GetDirectories(Path.Combine(Folder(pack), "Resources")),
            folder => Assert.Contains("Creative Commons Zero", File.ReadAllText(Path.Combine(folder, "License.txt")), StringComparison.Ordinal));

    private static AssetId IdOf(string file) => AssetFileSerializer.Load<Asset>(file).Asset.Id;

    // The assets of a pack, by their file under Assets
    private static Dictionary<string, Asset> Load(string pack)
    {
        var folder = Path.Combine(Folder(pack), "Assets");
        return Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            .ToDictionary(file => Path.GetRelativePath(folder, file).Replace('\\', '/'), file => AssetFileSerializer.Load<Asset>(file).Asset);
    }
}
