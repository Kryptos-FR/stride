using Stride.Core.Presentation.Dirtiables;
using Stride.Core.Presentation.Services;
using Stride.Core.Presentation.Tests.Helpers;
using Stride.Core.Transactions;

namespace Stride.Core.Presentation.Tests.Services;

/// <summary>
/// What the undo service records, and its completions, which the property grid waits on before it shows a selection: they
/// complete when the outermost transaction, undo or redo ends, whatever is nested in it.
/// </summary>
public sealed class TestUndoRedoService
{
    private readonly UndoRedoService service = new(10);

    [Fact]
    public void TheCompletionTakenBeforeANestedTransactionCompletesWhenTheOuterTransactionEnds()
    {
        var outer = service.CreateTransaction();
        var beforeNested = service.TransactionCompletion;
        var inner = service.CreateTransaction();
        var insideNested = service.TransactionCompletion;
        service.PushOperation(new CountingOperation());
        inner.Dispose();

        Assert.False(beforeNested.IsCompleted);
        Assert.False(insideNested.IsCompleted);
        Assert.False(service.TransactionCompletion.IsCompleted);

        outer.Dispose();

        Assert.True(beforeNested.IsCompleted);
        Assert.True(insideNested.IsCompleted);
        Assert.True(service.TransactionCompletion.IsCompleted);
    }

    [Fact]
    public void EachOuterTransactionHasACompletionOfItsOwn()
    {
        using (service.CreateTransaction())
        {
            service.PushOperation(new CountingOperation());
        }
        Assert.True(service.TransactionCompletion.IsCompleted);

        var transaction = service.CreateTransaction();
        var second = service.TransactionCompletion;
        Assert.False(second.IsCompleted);
        transaction.Dispose();
        Assert.True(second.IsCompleted);
    }

    [Fact]
    public void AnUndoStartedByAnUndoHandlerCompletesWithTheOuterUndo()
    {
        var first = new CountingOperation();
        var second = new CountingOperation();
        Push(first);
        Push(second);

        Task? outerCompletion = null;
        var nestedRan = false;
        service.Undone += (_, _) =>
        {
            if (nestedRan)
                return;
            nestedRan = true;
            outerCompletion = service.UndoRedoCompletion;
            service.Undo();
            Assert.True(service.UndoRedoInProgress);
            Assert.False(outerCompletion.IsCompleted);
        };

        service.Undo();

        Assert.True(nestedRan);
        Assert.Equal(1, first.Rollbacks);
        Assert.Equal(1, second.Rollbacks);
        Assert.True(outerCompletion!.IsCompleted);
        Assert.False(service.UndoRedoInProgress);
        Assert.True(service.UndoRedoCompletion.IsCompleted);
    }

    [Fact]
    public void ARedoStartedByARedoHandlerCompletesWithTheOuterRedo()
    {
        var first = new CountingOperation();
        var second = new CountingOperation();
        Push(first);
        Push(second);
        service.Undo();
        service.Undo();

        Task? outerCompletion = null;
        var nestedRan = false;
        service.Redone += (_, _) =>
        {
            if (nestedRan)
                return;
            nestedRan = true;
            outerCompletion = service.UndoRedoCompletion;
            service.Redo();
            Assert.True(service.UndoRedoInProgress);
            Assert.False(outerCompletion.IsCompleted);
        };

        service.Redo();

        Assert.True(nestedRan);
        Assert.Equal(1, first.Rollforwards);
        Assert.Equal(1, second.Rollforwards);
        Assert.True(outerCompletion!.IsCompleted);
        Assert.False(service.UndoRedoInProgress);
    }

    [Fact]
    public void UndoAndRedoDoNothingWhenThereIsNothingToUndoOrRedo()
    {
        var raised = 0;
        service.Undone += (_, _) => ++raised;
        service.Redone += (_, _) => ++raised;

        service.Undo();
        service.Redo();

        Assert.Equal(0, raised);
        Assert.False(service.CanUndo);
        Assert.False(service.CanRedo);
    }

    [Fact]
    public void ATransactionMadeByTheHandlerOfAnUndoIsNotRecorded()
    {
        var value = 1;
        // As a view model whose setter makes a transaction for each change, the ones of the undo included
        Push(new AnonymousDirtyingOperation([], () =>
        {
            using (service.CreateTransaction())
            {
                value = 0;
            }
        }, () => value = 1));

        service.Undo();

        Assert.Equal(0, value);
        Assert.True(service.CanRedo);
        Assert.Single(service.RetrieveAllTransactions());
    }

    [Fact]
    public void ATransactionMadeDuringAnUndoCompletesOnce()
    {
        ITransaction? transaction = null;
        Push(new AnonymousDirtyingOperation([], () => transaction = service.CreateTransaction(), null));
        service.Undo();

        transaction!.Complete();

        Assert.Throws<TransactionException>(transaction.Complete);
        Assert.Throws<TransactionException>(transaction.Dispose);
    }

    [Fact]
    public void CancelRollsTheChangesBackAndLeavesNothingToUndo()
    {
        var value = 1;
        var inProgress = false;
        var transaction = service.CreateTransaction();
        service.PushOperation(new AnonymousDirtyingOperation([], () => { value = 0; inProgress = service.UndoRedoInProgress; }, null));

        service.Cancel(transaction);
        transaction.Dispose();

        Assert.Equal(0, value);
        Assert.True(inProgress);
        Assert.False(service.CanUndo);
    }

    [Fact]
    public void ATransactionThatDoesNotFitDiscardsTheOldest()
    {
        var small = new UndoRedoService(1);
        var discarded = new List<string?>();
        small.TransactionDiscarded += (_, e) => discarded.AddRange(e.Transactions.Select(small.GetName));

        foreach (var name in new[] { "first", "second" })
        {
            using var transaction = small.CreateTransaction();
            small.PushOperation(new EmptyDirtyingOperation([]));
            small.SetName(transaction, name);
        }

        Assert.Equal(["first"], discarded);
        Assert.Equal(["second"], small.RetrieveAllTransactions().Select(small.GetName));
    }

    [Fact]
    public void AResizedServiceKeepsMoreTransactions()
    {
        var small = new UndoRedoService(1);
        small.Resize(2);

        for (var i = 0; i < 3; ++i)
        {
            using (small.CreateTransaction())
            {
                small.PushOperation(new EmptyDirtyingOperation([]));
            }
        }

        Assert.Equal(2, small.RetrieveAllTransactions().Count());
    }

    [Fact]
    public void ANameThatIsRemovedGivesTheTextOfTheOperationAgain()
    {
        var operation = new EmptyDirtyingOperation([]);

        service.SetName(operation, "Rename");
        Assert.Equal("Rename", service.GetName(operation));

        service.SetName(operation, null!);
        Assert.Equal(operation.ToString(), service.GetName(operation));
    }

    [Fact]
    public void SavingOneObjectKeepsTheOthersDirty()
    {
        var saved = new SimpleDirtiable();
        var other = new SimpleDirtiable();
        Push(new EmptyDirtyingOperation([saved, other]));

        service.NotifySave(saved);
        Assert.Equal((false, true), (saved.IsDirty, other.IsDirty));

        service.NotifySave();
        Assert.False(other.IsDirty);
    }

    private void Push(Operation operation)
    {
        using (service.CreateTransaction())
        {
            service.PushOperation(operation);
        }
    }

    private sealed class CountingOperation : Operation
    {
        public int Rollbacks { get; private set; }

        public int Rollforwards { get; private set; }

        protected override void Rollback() => ++Rollbacks;

        protected override void Rollforward() => ++Rollforwards;
    }
}
