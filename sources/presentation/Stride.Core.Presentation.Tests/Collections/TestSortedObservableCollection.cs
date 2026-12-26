// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Stride.Core.Presentation.Collections;
using Stride.Core.Presentation.Tests.Helpers;

namespace Stride.Core.Presentation.Tests.Collections;

/// <remarks>
/// The expected items are arrays: a collection expression would make a sorted collection too.
/// </remarks>
public sealed class TestSortedObservableCollection
{
    [Fact]
    public void ItemsAreSortedAsTheyAreAdded()
    {
        var collection = new SortedObservableCollection<int> { 5, 2, 9, 0, 5, 1 };

        Assert.Equal(new[] { 0, 1, 2, 5, 5, 9 }, collection);
    }

    [Fact]
    public void AddNotifiesTheIndexTheItemIsSortedAt()
    {
        var collection = new SortedObservableCollection<int> { 1, 5 };
        var recorder = new CollectionChangeRecorder(collection);

        collection.Add(3);

        Assert.Equal(["Add 1: 3"], recorder.Changes);
    }

    [Fact]
    public void InsertIgnoresTheIndexItIsGiven()
    {
        var collection = new SortedObservableCollection<int> { 1, 5 };

        collection.Insert(0, 3);

        Assert.Equal(new[] { 1, 3, 5 }, collection);
    }

    [Fact]
    public void ItsComparerReplacesTheOrderOfTheItems()
    {
        var comparer = Comparer<string>.Create((x, y) => y.Length.CompareTo(x.Length));

        Assert.Equal(new[] { "ccc", "bb", "a" }, new SortedObservableCollection<string>(comparer) { "a", "ccc", "bb" });
    }

    [Fact]
    public void ANullItemComesFirst()
    {
        // Compared with IComparable<string>, then with IComparable
        Assert.Equal(new[] { null, "a", "b" }, new SortedObservableCollection<string?> { "b", null, "a" });
        var item = new NamedItem("a");
        Assert.Equal(new[] { null, item }, new SortedObservableCollection<NamedItem?> { item, null });
    }

    [Fact]
    public void ATypeWithoutAnOrderNeedsAComparer()
    {
        Assert.Throws<ArgumentException>(() => new SortedObservableCollection<object>());
    }

    [Theory]
    [InlineData("a", 0)]
    [InlineData("c", 1)]
    [InlineData("e", 2)]
    [InlineData("d", -1)]
    public void BinarySearchFindsAnItemByAKey(string name, int expected)
    {
        var collection = new SortedObservableCollection<NamedItem> { new("c"), new("e"), new("a") };

        Assert.Equal(expected, collection.BinarySearch(name, (item, key) => string.CompareOrdinal(item.Name, key)));
        Assert.Equal(expected, collection.BinarySearch(new NamedItem(name)));
    }

    [Fact]
    public void BinarySearchByAKeyTheItemsDontCompareToNeedsAComparison()
    {
        Assert.Throws<ArgumentNullException>(() => new SortedObservableCollection<NamedItem>().BinarySearch("a"));
        // An item that compares to the key needs none
        Assert.Equal(1, new SortedObservableCollection<int> { 3, 1 }.BinarySearch<int>(3, null));
    }

    [Fact]
    public void TheOrderCantBeChangedByHand()
    {
        var collection = new SortedObservableCollection<int> { 1, 2, 3 };

        Assert.Throws<InvalidOperationException>(() => collection[0] = 10);
        Assert.Throws<InvalidOperationException>(() => collection.Move(0, 2));

        Assert.Equal(new[] { 1, 2, 3 }, collection);
    }
}
