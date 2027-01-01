// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Xunit;

namespace Stride.Core.Tests;

public sealed class PlatformFoldersTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("PlatformFoldersTests").FullName;

    public void Dispose() => Directory.Delete(root, recursive: true);

    private string Binaries => Path.Combine(root, "install");

    private string UserRoot => Path.Combine(root, "user");

    [Fact]
    public void AFolderIsInTheUsersFolderUnderTheNameOfTheApplication()
    {
        var directory = PlatformFolders.GetDesktopDirectory("local", Binaries, UserRoot, userDataFolder: null, "MyGame");

        Assert.Equal(Path.Combine(UserRoot, "MyGame", "local"), directory);
        Assert.True(Directory.Exists(directory));
        // The install folder may be read-only: nothing is written there
        Assert.False(Directory.Exists(Binaries));
    }

    [Theory]
    [InlineData("local")]
    [InlineData("roaming")]
    public void FilesOfAnEarlierVersionNextToTheExecutableStayInUse(string name)
    {
        // The saves of a player who updates a game made with Stride 4.5
        WriteFile(Path.Combine(Binaries, name, "saves", "save1.dat"));

        var directory = PlatformFolders.GetDesktopDirectory(name, Binaries, UserRoot, userDataFolder: null, "MyGame");

        Assert.Equal(Path.Combine(Binaries, name), directory);
        // The check that it can be written leaves nothing behind
        Assert.Equal(["saves"], Directory.EnumerateFileSystemEntries(directory).Select(Path.GetFileName));
    }

    [Fact]
    public void AnEmptyFolderNextToTheExecutableIsNotUsed()
    {
        // Stride 4.5 made the folders at each start, also in the games that wrote nothing there
        Directory.CreateDirectory(Path.Combine(Binaries, "local", "db", "tmp"));

        var directory = PlatformFolders.GetDesktopDirectory("local", Binaries, UserRoot, userDataFolder: null, "MyGame");

        Assert.Equal(Path.Combine(UserRoot, "MyGame", "local"), directory);
    }

    [Fact]
    public void AFolderThatCannotBeMadeDoesNotStopTheApplication()
    {
        // A file where the user's folder should be: the folder can't be made on any system, whatever the rights
        WriteFile(UserRoot);

        var directory = PlatformFolders.GetDesktopDirectory("cache", Binaries, UserRoot, userDataFolder: null, "MyGame");

        Assert.Equal(Path.Combine(UserRoot, "MyGame", "cache"), directory);
        Assert.False(Directory.Exists(directory));
    }

    private static void WriteFile(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "content");
    }
}
