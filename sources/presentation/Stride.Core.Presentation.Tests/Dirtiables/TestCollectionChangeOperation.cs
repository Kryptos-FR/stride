using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Stride.Core.Presentation.Dirtiables;
using Stride.Core.Presentation.Services;

namespace Stride.Core.Presentation.Tests.Dirtiables;

/// <summary>
/// The undo and redo of the changes a collection notifies, pushed on an undo service.
/// </summary>
public sealed class TestCollectionChangeOperation
{
    [Fact]
    public void AnAddedItemIsRemovedByTheUndo()
    {
        AssertUndoRedo(x => x.Add("ddd"), "aaa", "bbb", "ccc", "ddd");
    }

    [Fact]
    public void AnInsertedItemComesBackAtItsIndex()
    {
        AssertUndoRedo(x => x.Insert(1, "ddd"), "aaa", "ddd", "bbb", "ccc");
    }

    [Fact]
    public void ARemovedItemComesBackAtItsIndex()
    {
        AssertUndoRedo(x => x.RemoveAt(1), "aaa", "ccc");
    }

    [Fact]
    public void AReplacedItemComesBack()
    {
        AssertUndoRedo(x => x[1] = "ddd", "aaa", "ddd", "ccc");
    }

    [Theory]
    [InlineData(NotifyCollectionChangedAction.Add, new[] { "aaa" })]
    [InlineData(NotifyCollectionChangedAction.Remove, new[] { "aaa", "xxx", "yyy", "bbb", "ccc" })]
    [InlineData(NotifyCollectionChangedAction.Replace, new[] { "aaa", "xxx", "yyy" })]
    public void AChangeOfSeveralItemsIsUndoneAtOnce(NotifyCollectionChangedAction action, string[] expected)
    {
        var list = new List<string> { "aaa", "bbb", "ccc" };
        var service = new UndoRedoService(10);
        // Two items at index 1: added (bbb and ccc), or removed or replaced (xxx and yyy)
        using (service.CreateTransaction())
        {
            service.PushOperation(new CollectionChangeOperation(list, action, ["xxx", "yyy"], 1, []));
        }

        service.Undo();
        Assert.Equal(expected, list);
    }

    [Fact]
    public void AResetCantBeUndone()
    {
        var args = new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset);

        Assert.Throws<ArgumentException>(() => new CollectionChangeOperation(new List<string>(), args, []));
    }

    [Fact]
    [Trait("Defect", "The undo of a move in a collection does nothing")]
    public void AMovedItemStaysAtItsNewIndexAfterTheUndo()
    {
        var (list, service) = CreateTrackedList();

        list.Move(0, 2);
        Assert.True(service.CanUndo);
        service.Undo();

        // Expected: aaa, bbb, ccc, or no operation to undo
        Assert.Equal(["bbb", "ccc", "aaa"], list);
    }

    private static void AssertUndoRedo(Action<ObservableCollection<string>> change, params string[] expected)
    {
        var (list, service) = CreateTrackedList();

        change(list);
        Assert.Equal(expected, list);

        // Twice: each undo and redo prepares the next one
        for (var i = 0; i < 2; ++i)
        {
            service.Undo();
            Assert.Equal(["aaa", "bbb", "ccc"], list);
            service.Redo();
            Assert.Equal(expected, list);
        }
    }

    private static (ObservableCollection<string> List, UndoRedoService Service) CreateTrackedList()
    {
        var list = new ObservableCollection<string> { "aaa", "bbb", "ccc" };
        var service = new UndoRedoService(10);
        list.CollectionChanged += (_, e) =>
        {
            if (service.UndoRedoInProgress)
                return;
            using (service.CreateTransaction())
            {
                service.PushOperation(new CollectionChangeOperation(list, e, []));
            }
        };
        return (list, service);
    }
}
