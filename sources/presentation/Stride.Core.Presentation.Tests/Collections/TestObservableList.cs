// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Stride.Core.Presentation.Collections;
using Stride.Core.Presentation.Tests.Helpers;

namespace Stride.Core.Presentation.Tests.Collections;

public sealed class TestObservableList : ObservableListContract
{
    protected override IObservableList<string> Create(params string[] items) => new ObservableList<string>(items);

    [Fact]
    public void RemoveAllNotifiesOneReset()
    {
        var list = new ObservableList<string>(["aaa", "bbb", "ccc", "bbd"]);
        var recorder = new CollectionChangeRecorder(list);

        Assert.Equal(2, list.RemoveAll(x => x.StartsWith('b')));

        Assert.Equal(["aaa", "ccc"], list);
        Assert.Equal(["Reset"], recorder.Changes);
    }

    [Fact]
    public void RemoveAllNotifiesNothingWhenNoItemMatches()
    {
        var list = new ObservableList<string>(["aaa", "bbb"]);
        var recorder = new CollectionChangeRecorder(list);

        Assert.Equal(0, list.RemoveAll(x => x == "zzz"));

        Assert.Equal(["aaa", "bbb"], list);
        Assert.Empty(recorder.Changes);
    }
}
