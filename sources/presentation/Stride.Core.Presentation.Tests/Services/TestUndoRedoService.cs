using Stride.Core.Presentation.Services;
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
