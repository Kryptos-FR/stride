// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Stride.Core.Presentation.Dirtiables;
using Stride.Core.Presentation.Tests.Helpers;
using Stride.Core.Transactions;

namespace Stride.Core.Presentation.Tests.Dirtiables;

/// <summary>
/// When an object is dirty: its state is not the saved one, whatever was undone, redone or discarded since.
/// </summary>
public sealed class TestDirtiable : IDisposable
{
    private readonly ITransactionStack stack = TransactionStackFactory.Create(5);
    private readonly DirtiableManager manager;
    private readonly SimpleDirtiable dirtiable = new();

    public TestDirtiable()
    {
        manager = new DirtiableManager(stack);
    }

    public void Dispose() => manager.Dispose();

    [Fact]
    public void AChangeMakesItDirtyUntilItIsUndone()
    {
        Change(stack, dirtiable);
        Assert.True(dirtiable.IsDirty);

        stack.Rollback();
        Assert.False(dirtiable.IsDirty);

        stack.Rollforward();
        Assert.True(dirtiable.IsDirty);
    }

    [Fact]
    public void EachSaveMakesItCleanAndEachStepFromItDirty()
    {
        Change(stack, dirtiable);
        manager.CreateSnapshot();
        Assert.False(dirtiable.IsDirty);

        stack.Rollback();
        Assert.True(dirtiable.IsDirty);
        manager.CreateSnapshot();
        Assert.False(dirtiable.IsDirty);

        stack.Rollforward();
        Assert.True(dirtiable.IsDirty);
        manager.CreateSnapshot();
        Assert.False(dirtiable.IsDirty);
    }

    [Fact]
    public void AChangeNestedInATransactionMakesItDirty()
    {
        using (stack.CreateTransaction())
        {
            Change(stack, new SimpleDirtiable());
            using (stack.CreateTransaction())
            {
                stack.PushOperation(new SimpleDirtyingOperation(new SimpleDirtiable()));
                stack.PushOperation(new SimpleDirtyingOperation(dirtiable));
            }
        }

        Assert.True(dirtiable.IsDirty);
    }

    [Fact]
    public void SavingOneObjectLeavesTheOtherOneToItsOwnChanges()
    {
        var other = new SimpleDirtiable();
        Change(stack, dirtiable, other);

        manager.CreateSnapshot(dirtiable);
        Assert.Equal((false, true), (dirtiable.IsDirty, other.IsDirty));

        stack.Rollback();
        Assert.Equal((true, false), (dirtiable.IsDirty, other.IsDirty));

        stack.Rollforward();
        Assert.Equal((false, true), (dirtiable.IsDirty, other.IsDirty));
    }

    [Fact]
    public void ASaveOfEverythingReplacesTheSaveOfOneObject()
    {
        Change(stack, dirtiable);
        manager.CreateSnapshot(dirtiable);
        stack.Rollback();
        Assert.True(dirtiable.IsDirty);

        manager.CreateSnapshot();
        Assert.False(dirtiable.IsDirty);

        stack.Rollforward();
        Assert.True(dirtiable.IsDirty);
    }

    [Fact]
    public void ItStaysDirtyWhenTheRedoOfItsSavedChangeIsDropped()
    {
        Change(stack, dirtiable);
        manager.CreateSnapshot();
        stack.Rollback();
        // A new transaction drops the redo of the saved operation, which can't be done again
        Change(stack, dirtiable);

        stack.Rollback();
        Assert.True(dirtiable.IsDirty);

        manager.CreateSnapshot();
        Assert.False(dirtiable.IsDirty);
    }

    [Fact]
    public void ASavedChangeThatAFullStackDiscardsLeavesItClean()
    {
        var small = TransactionStackFactory.Create(1);
        using var smallManager = new DirtiableManager(small);
        Change(small, dirtiable);
        smallManager.CreateSnapshot();
        // The stack is full: this transaction discards the saved one, which stays done
        Change(small, dirtiable);
        Assert.True(dirtiable.IsDirty);

        small.Rollback();
        Assert.False(dirtiable.IsDirty);
    }

    [Fact]
    public void AnUnsavedChangeThatAFullStackDiscardsLeavesItDirty()
    {
        var small = TransactionStackFactory.Create(1);
        using var smallManager = new DirtiableManager(small);
        Change(small, dirtiable);
        Change(small, dirtiable);

        small.Rollback();
        Assert.True(dirtiable.IsDirty);
    }

    private static void Change(ITransactionStack stack, params IDirtiable[] dirtiables)
    {
        using (stack.CreateTransaction())
        {
            stack.PushOperation(new SimpleDirtyingOperation(dirtiables));
        }
    }
}
