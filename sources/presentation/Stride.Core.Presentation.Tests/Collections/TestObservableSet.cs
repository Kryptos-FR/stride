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
    public void SettingAnIndexToAnItemItContainsElsewhereThrowsAndKeepsBothItems()
    {
        var set = new ObservableSet<string>(["aaa", "bbb", "ccc"]);

        Assert.Throws<InvalidOperationException>(() => set[1] = "ccc");

        Assert.Equal(new[] { "aaa", "bbb", "ccc" }, set);
        // Both are still known as contained
        set.AddRange(["bbb", "ccc"]);
        Assert.Equal(3, set.Count);
    }
}
