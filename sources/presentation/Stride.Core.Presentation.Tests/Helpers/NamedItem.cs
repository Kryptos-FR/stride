// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Stride.Core.Presentation.ViewModels;

namespace Stride.Core.Presentation.Tests.Helpers;

/// <summary>
/// An item that is sorted by its name, and notifies when its name or its description changes.
/// </summary>
internal sealed class NamedItem(string name) : ViewModelBase, IComparable
{
    private string name = name;
    private string? description;

    public string Name { get => name; set => SetValue(ref name, value); }

    public string? Description { get => description; set => SetValue(ref description, value); }

    /// <summary>
    /// Changes the name and runs an action between the two notifications.
    /// </summary>
    public void Rename(string newName, Action whileChanging) => SetValue(ref name, newName, whileChanging, nameof(Name));

    public int CompareTo(object? obj) => obj is null ? 1 : string.CompareOrdinal(Name, ((NamedItem)obj).Name);

    public override string ToString() => Name;
}
