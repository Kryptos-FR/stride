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
    public void TheOrderCantBeChangedByHand()
    {
        var collection = new SortedObservableCollection<int> { 1, 2, 3 };

        Assert.Throws<InvalidOperationException>(() => collection[0] = 10);
        Assert.Throws<InvalidOperationException>(() => collection.Move(0, 2));

        Assert.Equal(new[] { 1, 2, 3 }, collection);
    }
}
