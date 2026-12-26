using Stride.Core.Presentation.Services;

namespace Stride.Core.Presentation.Tests.Services;

/// <summary>
/// The buttons of the message boxes: which one Enter and Escape press.
/// </summary>
public sealed class TestDialogButtons
{
    [Theory]
    [InlineData(MessageBoxButton.OK, new[] { MessageBoxResult.OK }, MessageBoxResult.OK, MessageBoxResult.OK)]
    [InlineData(MessageBoxButton.OKCancel, new[] { MessageBoxResult.OK, MessageBoxResult.Cancel }, MessageBoxResult.OK, MessageBoxResult.Cancel)]
    [InlineData(MessageBoxButton.YesNo, new[] { MessageBoxResult.Yes, MessageBoxResult.No }, MessageBoxResult.Yes, MessageBoxResult.No)]
    [InlineData(MessageBoxButton.YesNoCancel, new[] { MessageBoxResult.Yes, MessageBoxResult.No, MessageBoxResult.Cancel }, MessageBoxResult.Yes, MessageBoxResult.Cancel)]
    public void EnterAndEscapeEachPressOneButton(MessageBoxButton buttons, MessageBoxResult[] expected, MessageBoxResult enter, MessageBoxResult escape)
    {
        var infos = IDialogService.GetButtons(buttons);

        Assert.Equal(expected, infos.Select(x => (MessageBoxResult)x.Result));
        Assert.Equal(enter, (MessageBoxResult)Assert.Single(infos, x => x.IsDefault).Result);
        Assert.Equal(escape, (MessageBoxResult)Assert.Single(infos, x => x.IsCancel).Result);
    }
}
