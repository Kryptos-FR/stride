// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Stride.Core.Presentation.Collections;
using Stride.Core.Presentation.Tests.Helpers;

namespace Stride.Core.Presentation.Tests.Collections;

public sealed class TestObservableSet : ObservableListContract
{
    protected override IObservableList<string> Create(params string[] items) => new ObservableSet<string>(items);

    [Fact]
    public void ItKeepsTheFirstOfTheDuplicatesItIsMadeWith()
    {
        Assert.Equal(new[] { "aaa", "bbb", "ccc" }, new ObservableSet<string>(["aaa", "bbb", "ccc", "bbb"]));
    }

    [Fact]
    public void AddingAnItemItContainsChangesAndNotifiesNothing()
    {
        var set = new ObservableSet<string>(["aaa", "bbb"]);
        var recorder = new CollectionChangeRecorder(set);

        set.Add("aaa");
        set.Insert(0, "bbb");

        Assert.Equal(new[] { "aaa", "bbb" }, set);
        Assert.Empty(recorder.Changes);
    }

    [Fact]
    public void AddRangeNotifiesOnlyTheItemsItDidNotContain()
    {
        var set = new ObservableSet<string>(["aaa", "bbb"]);
        var recorder = new CollectionChangeRecorder(set);

        set.AddRange(["bbb", "ccc", "ccc"]);

        Assert.Equal(new[] { "aaa", "bbb", "ccc" }, set);
        Assert.Equal(["Add 2: ccc"], recorder.Changes);
    }

    [Fact]
    public void SettingAnIndexToAnItemItContainsElsewhereThrowsAndKeepsBothItems()
    {
        var set = new ObservableSet<string>(["aaa", "bbb", "ccc"]);

        Assert.Throws<InvalidOperationException>(() => set[1] = "ccc");

        Assert.Equal(new[] { "aaa", "bbb", "ccc" }, set);
        // Both are still known as contained
        set.AddRange(["bbb", "ccc"]);
        Assert.Equal(3, set.Count);
    }

    [Fact]
    public void AnItemCanBeAddedAgainOnceItIsGone()
    {
        var set = new ObservableSet<string>(["aaa", "bbb", "ccc"]);

        set.Remove("aaa");
        set[0] = "ddd";
        set.AddRange(["aaa", "bbb"]);
        Assert.Equal(new[] { "ddd", "ccc", "aaa", "bbb" }, set);

        set.Clear();
        set.Add("ddd");
        Assert.Equal(new[] { "ddd" }, set);
    }

    [Fact]
    public void ItsComparerDecidesWhatIsADuplicate()
    {
        var set = new ObservableSet<string>(StringComparer.OrdinalIgnoreCase, ["aaa", "AAA", "bbb"]);

        Assert.Equal(new[] { "aaa", "bbb" }, set);
    }

    [Fact]
    [Trait("Defect", "ObservableSet finds items without its comparer")]
    public void ItsComparerIsNotUsedToFindAnItem()
    {
        var set = new ObservableSet<string>(StringComparer.OrdinalIgnoreCase, ["aaa"]);

        // Expected: "AAA" is found and removed, since adding it is refused as a duplicate
        Assert.DoesNotContain("AAA", set);
        Assert.Equal(-1, set.IndexOf("AAA"));
        Assert.False(set.Remove("AAA"));
    }
}
