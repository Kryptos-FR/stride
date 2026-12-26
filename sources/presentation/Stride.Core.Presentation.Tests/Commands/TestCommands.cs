using Stride.Core.Presentation.Commands;
using Stride.Core.Presentation.ViewModels;

namespace Stride.Core.Presentation.Tests.Commands;

public sealed class TestCommands
{
    private readonly ViewModelServiceProvider services = new();

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void ACommandCanExecuteWhenItIsEnabledAndItsConditionIsMet(bool isEnabled, bool condition, bool expected)
    {
        Assert.Equal(expected, new AnonymousCommand(services, () => { }, () => condition) { IsEnabled = isEnabled }.CanExecute());
        Assert.Equal(expected, new AnonymousCommand<int>(services, _ => { }, _ => condition) { IsEnabled = isEnabled }.CanExecute(1));
    }

    [Fact]
    public void DisablingACommandTellsItsButtonsOnce()
    {
        var command = new AnonymousCommand(services, () => { });
        var raised = 0;
        command.CanExecuteChanged += (_, _) => ++raised;

        command.IsEnabled = false;
        command.IsEnabled = false;

        Assert.Equal(1, raised);
    }

    [Fact]
    public void ACommandGetsItsParameter()
    {
        var received = new List<object?>();

        new AnonymousCommand(services, received.Add).Execute("text");
        new AnonymousCommand<string>(services, received.Add).Execute("typed");
        new AnonymousTaskCommand<int>(services, x => { received.Add(x); return Task.CompletedTask; }).Execute(3);

        Assert.Equal(["text", "typed", 3], received);
    }

    [Fact]
    public void AMissingParameterIsTheDefaultValueOfItsType()
    {
        var received = new List<object?>();

        new AnonymousCommand<int>(services, x => received.Add(x), x => x == 0).Execute();
        new AnonymousCommand<string>(services, received.Add).Execute();

        Assert.Equal([0, null], received);
    }

    [Fact]
    public void AParameterOfAnotherTypeThrows()
    {
        var command = new AnonymousCommand<int>(services, _ => { });

        Assert.Throws<ArgumentException>(() => command.Execute("1"));
        Assert.Throws<ArgumentException>(() => command.CanExecute("1"));
    }

    [Fact]
    public void TheDisabledCommandNeverExecutes()
    {
        Assert.False(DisabledCommand.Instance.IsEnabled);
        Assert.False(DisabledCommand.Instance.CanExecute(null));
        Assert.Throws<InvalidOperationException>(() => DisabledCommand.Instance.Execute(null));
    }

    [Fact]
    [Trait("Defect", "DisabledCommand accepts to be enabled and refuses to be disabled")]
    public void TheDisabledCommandRefusesToBeDisabledInsteadOfEnabled()
    {
        // Expected: the reverse, true throws and false is accepted
        DisabledCommand.Instance.IsEnabled = true;
        Assert.Throws<InvalidOperationException>(() => DisabledCommand.Instance.IsEnabled = false);

        Assert.False(DisabledCommand.Instance.IsEnabled);
    }
}
