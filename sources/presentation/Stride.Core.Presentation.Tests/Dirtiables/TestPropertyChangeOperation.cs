using Stride.Core.Presentation.Dirtiables;
using Stride.Core.Presentation.Services;
using Stride.Core.Presentation.Tests.Helpers;

namespace Stride.Core.Presentation.Tests.Dirtiables;

public sealed class TestPropertyChangeOperation
{
    private readonly UndoRedoService service = new(10);
    private readonly SimpleDirtiable dirtiable = new();

    private sealed class Lamp
    {
        public string Name { get; set; } = "lamp";

        public int Power { get; set; } = 1;

        internal string Color { get; set; } = "white";
    }

    [Fact]
    public void TheChangesOfAPropertyInOneTransactionAreUndoneAndRedoneAsOne()
    {
        var lamp = new Lamp();
        using (service.CreateTransaction())
        {
            Push(lamp, nameof(Lamp.Power), lamp.Power, () => lamp.Power = 2);
            Push(lamp, nameof(Lamp.Power), lamp.Power, () => lamp.Power = 3);
        }

        Assert.Single(service.RetrieveAllTransactions().Single().Operations);
        service.Undo();
        Assert.Equal(1, lamp.Power);
        service.Redo();
        Assert.Equal(3, lamp.Power);
    }

    [Fact]
    public void TheChangesOfTwoObjectsInOneTransactionAreAllUndone()
    {
        var first = new Lamp();
        var second = new Lamp();
        using (service.CreateTransaction())
        {
            Push(first, nameof(Lamp.Power), first.Power, () => first.Power = 2);
            Push(second, nameof(Lamp.Power), second.Power, () => second.Power = 3);
        }

        service.Undo();

        Assert.Equal((1, 1), (first.Power, second.Power));
    }

    [Fact]
    [Trait("Defect", "The undo of two property changes in one transaction only restores the first one")]
    public void OnlyTheFirstOfTwoPropertiesChangedInOneTransactionIsUndone()
    {
        var lamp = new Lamp();
        using (service.CreateTransaction())
        {
            Push(lamp, nameof(Lamp.Name), lamp.Name, () => lamp.Name = "sun");
            Push(lamp, nameof(Lamp.Power), lamp.Power, () => lamp.Power = 2);
        }

        service.Undo();

        Assert.Equal("lamp", lamp.Name);
        // Expected: 1, the power is restored too
        Assert.Equal(2, lamp.Power);
    }

    [Fact]
    public void ANonPublicPropertyIsUndoneWhenAsked()
    {
        var lamp = new Lamp();
        using (service.CreateTransaction())
        {
            service.PushOperation(new PropertyChangeOperation(nameof(Lamp.Color), lamp, lamp.Color, [dirtiable], nonPublic: true));
            lamp.Color = "red";
        }

        service.Undo();
        Assert.Equal("white", lamp.Color);
        service.Redo();
        Assert.Equal("red", lamp.Color);
    }

    private void Push(Lamp lamp, string property, object previousValue, Action change)
    {
        change();
        service.PushOperation(new PropertyChangeOperation(property, lamp, previousValue, [dirtiable]));
    }
}
