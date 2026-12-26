// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Stride.Core.Presentation.Tests.Helpers;

/// <summary>
/// Records what a collection notifies, as texts such as <c>Add 1: ddd</c>.
/// </summary>
internal sealed class CollectionChangeRecorder
{
    public CollectionChangeRecorder(INotifyCollectionChanged collection)
    {
        collection.CollectionChanged += (_, e) => Changes.Add(Describe(e));
        if (collection is INotifyPropertyChanged properties)
            properties.PropertyChanged += (_, e) => ChangedProperties.Add(e.PropertyName);
    }

    public List<string> Changes { get; } = [];

    public HashSet<string?> ChangedProperties { get; } = [];

    private static string Describe(NotifyCollectionChangedEventArgs e) => e.Action switch
    {
        NotifyCollectionChangedAction.Add => $"Add {e.NewStartingIndex}: {Join(e.NewItems)}",
        NotifyCollectionChangedAction.Remove => $"Remove {e.OldStartingIndex}: {Join(e.OldItems)}",
        NotifyCollectionChangedAction.Replace => $"Replace {e.NewStartingIndex}: {Join(e.OldItems)} by {Join(e.NewItems)}",
        NotifyCollectionChangedAction.Move => $"Move {e.OldStartingIndex} to {e.NewStartingIndex}: {Join(e.NewItems)}",
        _ => e.Action.ToString(),
    };

    private static string Join(IList? items) => string.Join(", ", items!.Cast<object>());
}
