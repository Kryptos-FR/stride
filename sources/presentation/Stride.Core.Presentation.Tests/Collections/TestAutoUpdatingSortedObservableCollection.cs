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
}
