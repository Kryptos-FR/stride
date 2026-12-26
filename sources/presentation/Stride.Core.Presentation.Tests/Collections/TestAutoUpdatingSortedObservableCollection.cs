// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.ComponentModel;
using Stride.Core.Presentation.Collections;
using Stride.Core.Presentation.Tests.Helpers;

namespace Stride.Core.Presentation.Tests.Collections;

public sealed class TestAutoUpdatingSortedObservableCollection
{
    [Theory]
    [InlineData("a", "Move 1 to 0: a")]
    [InlineData("z", "Move 1 to 2: z")]
    [InlineData("f", null)]
    public void AnItemMovesWhenItsNameChangesItsPlace(string newName, string? expectedChange)
    {
        var item = new NamedItem("g");
        var collection = new AutoUpdatingSortedObservableCollection<NamedItem> { new("s"), new("e"), item };
        var recorder = new CollectionChangeRecorder(collection);

        item.Name = newName;

        Assert.Equal(collection.Select(x => x.Name).Order(StringComparer.Ordinal), collection.Select(x => x.Name));
        Assert.Equal(expectedChange is null ? [] : [expectedChange], recorder.Changes);
    }

    [Fact]
    public void AnItemThatIsGoneIsNotFollowedAnymore()
    {
        var removed = new NamedItem("a");
        var cleared = new NamedItem("b");
        var collection = new AutoUpdatingSortedObservableCollection<NamedItem> { removed, cleared };
        collection.Remove(removed);
        collection.Clear();
        collection.Add(new NamedItem("c"));
        var recorder = new CollectionChangeRecorder(collection);

        removed.Name = "x";
        cleared.Name = "y";

        Assert.Empty(recorder.Changes);
    }

    [Fact]
    public void OnlyTheGivenPropertiesAreFollowed()
    {
        var first = new NamedItem("a") { Description = "1" };
        var second = new NamedItem("b") { Description = "2" };
        var collection = new AutoUpdatingSortedObservableCollection<NamedItem>(
            (x, y) => string.CompareOrdinal(x.Description, y.Description), nameof(NamedItem.Description)) { first, second };

        // Two items can't change at the same time, unless the property doesn't sort them
        first.Rename("c", () => second.Name = "d");
        Assert.Equal(new[] { first, second }, collection);

        first.Description = "3";
        Assert.Equal(new[] { second, first }, collection);
    }

    [Fact]
    public void AnItemAddedWhileItsNameChangesIsSortedByItsNewName()
    {
        var item = new NamedItem("a");
        var collection = new AutoUpdatingSortedObservableCollection<NamedItem> { new("m") };

        item.Rename("z", () => collection.Add(item));
        Assert.Equal(["m", "z"], collection.Select(x => x.Name));

        // It is followed as the others from there
        item.Name = "b";
        Assert.Equal(["b", "m"], collection.Select(x => x.Name));
    }

    [Fact]
    public void AnItemRemovedWhileItsNameChangesLetsTheOthersChange()
    {
        var item = new NamedItem("a");
        var other = new NamedItem("m");
        var collection = new AutoUpdatingSortedObservableCollection<NamedItem> { item, other, new("s") };

        item.Rename("z", () => collection.Remove(item));
        other.Name = "t";

        Assert.Equal(["s", "t"], collection.Select(x => x.Name));
    }

    [Fact]
    public void TwoItemsThatChangeAtTheSameTimeThrow()
    {
        var item = new NamedItem("a");
        var other = new NamedItem("b");
        _ = new AutoUpdatingSortedObservableCollection<NamedItem> { item, other };

        Assert.Throws<InvalidOperationException>(() => item.Rename("c", () => other.Name = "d"));
    }

    [Fact]
    [Trait("Defect", "AutoUpdatingSortedObservableCollection follows the wrong one of two equal items")]
    public void ARenamedItemStaysAtItsPlaceWhenAnotherHadTheSameName()
    {
        var first = new NamedItem("m");
        var second = new NamedItem("m");
        var collection = new AutoUpdatingSortedObservableCollection<NamedItem>();
        collection.Add(first);
        collection.Add(second);
        // The binary search finds one of the two, whichever of them changes: rename the other one
        var found = collection[collection.BinarySearch(first)];
        var renamed = found == first ? second : first;

        renamed.Name = collection.IndexOf(renamed) == 0 ? "z" : "a";

        // Expected: the renamed item moves, so that the names are in order
        Assert.NotEqual(collection.Select(x => x.Name).Order(StringComparer.Ordinal), collection.Select(x => x.Name));
    }

    [Fact]
    [Trait("Defect", "AutoUpdatingSortedObservableCollection stops working when it is cleared while an item changes")]
    public void ClearingWhileAnItemChangesKeepsItAsTheChangingItem()
    {
        var item = new NamedItem("a");
        var collection = new AutoUpdatingSortedObservableCollection<NamedItem> { item };
        item.Rename("b", () => collection.Clear());

        var added = new NamedItem("c");
        collection.Add(added);

        // Expected: no exception, as when the item is removed while it changes
        Assert.Throws<InvalidOperationException>(() => added.Name = "d");
    }
}
