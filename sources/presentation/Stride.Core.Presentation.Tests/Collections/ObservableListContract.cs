// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Stride.Core.Presentation.Collections;
using Stride.Core.Presentation.Tests.Helpers;

namespace Stride.Core.Presentation.Tests.Collections;

/// <summary>
/// What every <see cref="IObservableList{T}"/> does: each change is notified with its items and their index, which the undo of a
/// collection change and the views rely on.
/// </summary>
public abstract class ObservableListContract
{
    protected abstract IObservableList<string> Create(params string[] items);

    [Fact]
    public void AddNotifiesTheItemAtTheEnd()
    {
        AssertChange(x => x.Add("ddd"), ["aaa", "bbb", "ccc", "ddd"], "Add 3: ddd");
    }

    [Fact]
    public void AddRangeKeepsTheOrderAndNotifiesEachItem()
    {
        AssertChange(x => x.AddRange(["ddd", "eee"]), ["aaa", "bbb", "ccc", "ddd", "eee"], "Add 3: ddd", "Add 4: eee");
    }

    [Fact]
    public void InsertNotifiesTheItemAtItsIndex()
    {
        AssertChange(x => x.Insert(1, "ddd"), ["aaa", "ddd", "bbb", "ccc"], "Add 1: ddd");
    }

    [Fact]
    public void RemoveNotifiesTheIndexTheItemHad()
    {
        AssertChange(x => x.Remove("bbb"), ["aaa", "ccc"], "Remove 1: bbb");
    }

    [Fact]
    public void RemoveAtNotifiesTheItemThatWasThere()
    {
        AssertChange(x => x.RemoveAt(1), ["aaa", "ccc"], "Remove 1: bbb");
    }

    [Fact]
    public void ClearNotifiesOneReset()
    {
        AssertChange(x => x.Clear(), [], "Reset");
    }

    [Fact]
    public void SettingAnIndexNotifiesTheOldAndTheNewItem()
    {
        var list = Create("aaa", "bbb", "ccc");
        var recorder = new CollectionChangeRecorder(list);

        list[1] = "ddd";

        Assert.Equal(["aaa", "ddd", "ccc"], list);
        Assert.Equal(["Replace 1: bbb by ddd"], recorder.Changes);
        // The number of items is the same
        Assert.DoesNotContain("Count", recorder.ChangedProperties);
    }

    private void AssertChange(Action<IObservableList<string>> change, string[] expectedItems, params string[] expectedChanges)
    {
        var list = Create("aaa", "bbb", "ccc");
        var recorder = new CollectionChangeRecorder(list);

        change(list);

        Assert.Equal(expectedItems, list);
        Assert.Equal(expectedChanges, recorder.Changes);
        Assert.Superset(new HashSet<string?> { "Count", "Item[]" }, recorder.ChangedProperties);
    }
}
