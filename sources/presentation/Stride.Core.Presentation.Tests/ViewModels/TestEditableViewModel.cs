// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Collections.ObjectModel;
using Stride.Core.Presentation.Dirtiables;
using Stride.Core.Presentation.Services;
using Stride.Core.Presentation.ViewModels;

namespace Stride.Core.Presentation.Tests.ViewModels;

public sealed class TestEditableViewModel
{
    private readonly UndoRedoService undoRedo = new(10);
    private readonly ViewModelServiceProvider services;

    public TestEditableViewModel()
    {
        services = new ViewModelServiceProvider([new NullDispatcherService(), undoRedo]);
    }

    private sealed class Item : DirtiableEditableViewModel
    {
        private string? name;
        private string? title;
        private string? status;
        private int size;
        private int width;
        private int height;

        public Item(IViewModelServiceProvider serviceProvider)
            : base(serviceProvider)
        {
            DependentProperties.Add(nameof(Size), [nameof(Description)]);
            DependentProperties.Add(nameof(Width), [nameof(Ratio)]);
            DependentProperties.Add(nameof(Height), [nameof(Ratio)]);
            RegisterMemberCollectionForActionStack(nameof(Tags), Tags);
        }

        public string? Name { get => name; set => SetValue(ref name, value); }

        // Changes the name too
        public string? Title { get => title; set => SetValue(ref title, value, () => Name = value); }

        public string? Status { get => status; set => SetValueUncancellable(ref status, value); }

        public int Size { get => size; set => SetValue(size != value, () => size = value); }

        public string Description { get => $"Size {size}"; set => Size = int.Parse(value["Size ".Length..]); }

        public int Width { get => width; set => SetValue(ref width, value); }

        public int Height { get => height; set => SetValue(ref height, value); }

        // Changes the width
        public double Ratio { get => (double)width / height; set => Width = (int)(value * height); }

        public ObservableCollection<string> Tags { get; } = [];

        public void Resize(int newWidth, int newHeight)
        {
            SetValue(() => { width = newWidth; height = newHeight; }, nameof(Width), nameof(Height));
        }

        public void SetSizeUncancellable(int value) => SetValueUncancellable(size != value, () => size = value, nameof(Size));

        public void SetTagsSilently(params string[] tags)
        {
            using (SuspendNotificationForCollectionChange(nameof(Tags)))
            {
                Tags.Clear();
                foreach (var tag in tags)
                    Tags.Add(tag);
            }
        }
    }

    [Fact]
    public void ItNeedsAnUndoService()
    {
        Assert.Throws<ArgumentException>(() => new Item(new ViewModelServiceProvider([new NullDispatcherService()])));
    }

    [Fact]
    public void AnUncancellableChangeNeedsNoUndoService()
    {
        // As a session that is destroyed: its services are gone, and a plugin that leaves it clears what it set there
        var item = new Item(services) { Status = "open" };
        services.UnregisterService(undoRedo);

        item.Status = null;

        Assert.Null(item.Status);
    }

    [Fact]
    public void AChangeCanBeUndoneAndAnUncancellableOneStays()
    {
        var item = new Item(services) { Name = "first", Status = "set" };

        undoRedo.Undo();
        Assert.Null(item.Name);
        Assert.Equal("set", item.Status);

        undoRedo.Redo();
        Assert.Equal("first", item.Name);
    }

    [Fact]
    public void SettingTheSameValueRecordsNothing()
    {
        var item = new Item(services);

        item.Name = null;
        item.Size = 0;

        Assert.False(undoRedo.CanUndo);
        Assert.False(item.IsDirty);
    }

    [Fact]
    public void AChangeIsNamedAfterItsProperty()
    {
        _ = new Item(services) { Name = "first" };

        Assert.Equal("Update property 'Name'", undoRedo.GetName(undoRedo.RetrieveAllTransactions().Single()));
    }

    [Fact]
    public void AnObjectIsDirtyUntilItsChangeIsSavedOrUndone()
    {
        var item = new Item(services);
        var changed = new List<string?>();
        item.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        item.Name = "first";
        Assert.True(item.IsDirty);
        Assert.Equal(["Name", "IsDirty"], changed);

        undoRedo.NotifySave();
        Assert.False(item.IsDirty);

        undoRedo.Undo();
        Assert.True(item.IsDirty);
        // The dirty flag itself is not a change to undo
        Assert.Single(undoRedo.RetrieveAllTransactions());
    }

    [Fact]
    [Trait("Defect", "The undo of two property changes in one transaction only restores the first one")]
    public void AChangeThatMakesAnotherOneIsNotUndoneItself()
    {
        var item = new Item(services) { Title = "first" };

        undoRedo.Undo();

        Assert.Null(item.Name);
        // Expected: null, the title is restored too
        Assert.Equal("first", item.Title);
        Assert.False(undoRedo.CanUndo);
    }

    [Fact]
    public void APropertyWithoutAFieldIsUndoneToo()
    {
        var item = new Item(services) { Size = 3 };

        undoRedo.Undo();
        Assert.Equal(0, item.Size);

        item.SetSizeUncancellable(4);
        Assert.Equal("Size 4", item.Description);
        Assert.False(undoRedo.CanUndo);
    }

    [Fact]
    [Trait("Defect", "Two properties changed at once can't have the same dependent property")]
    public void ChangingTwoPropertiesWithTheSameDependentPropertyThrows()
    {
        // Expected: the item is resized, and Undo restores both properties
        Assert.Throws<ArgumentException>(() => new Item(services).Resize(4, 2));
    }

    [Fact]
    public void AChangeOfATrackedCollectionIsUndoneAndMakesTheObjectDirty()
    {
        var item = new Item(services);

        item.Tags.Add("new");
        Assert.True(item.IsDirty);

        undoRedo.Undo();
        Assert.Empty(item.Tags);
        Assert.False(item.IsDirty);
        undoRedo.Redo();
        Assert.Equal(["new"], item.Tags);
        Assert.Single(undoRedo.RetrieveAllTransactions());
    }

    [Fact]
    public void AChangeOfASuspendedCollectionIsNotRecorded()
    {
        var item = new Item(services);

        item.SetTagsSilently("a", "b");
        Assert.False(undoRedo.CanUndo);

        // Only while it is suspended
        item.Tags.Add("c");
        undoRedo.Undo();
        Assert.Equal(["a", "b"], item.Tags);
    }

    [Fact]
    [Trait("Defect", "Clearing a tracked collection throws once it is empty")]
    public void ClearingATrackedCollectionThrowsAndCantBeUndone()
    {
        var item = new Item(services);
        item.Tags.Add("new");

        // Expected: no exception, and Undo brings the items back
        Assert.Throws<ArgumentException>(item.Tags.Clear);
        Assert.Empty(item.Tags);
    }
}
