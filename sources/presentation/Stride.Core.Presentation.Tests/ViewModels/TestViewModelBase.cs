using Stride.Core.Presentation.Tests.Helpers;
using Stride.Core.Presentation.ViewModels;

namespace Stride.Core.Presentation.Tests.ViewModels;

/// <summary>
/// The notifications of the view models, which the views rely on.
/// </summary>
public sealed class TestViewModelBase
{
    private sealed class Rectangle : DispatcherViewModel
    {
        private int width;
        private int height;

        public Rectangle(IViewModelServiceProvider serviceProvider)
            : base(serviceProvider)
        {
            DependentProperties.Add(nameof(Width), [nameof(Area)]);
            DependentProperties.Add(nameof(Area), [nameof(Summary)]);
        }

        public int Width { get => width; set => SetValue(ref width, value); }

        public int Height { get => height; set => SetValue(height != value, () => height = value); }

        public int Area => width * height;

        public string Summary => $"Area {Area}";

        public void Resize(int newWidth, int newHeight) => SetValue(() => { width = newWidth; height = newHeight; }, nameof(Width), nameof(Height));

        public void SetNothing() => SetValue(ref width, 1, []);

        public void Use() => EnsureNotDestroyed();
    }

    private readonly List<string> events = [];

    [Fact]
    public void AChangeNotifiesThePropertiesThatDependOnItBeforeAndAfter()
    {
        var rectangle = CreateRecorded();

        rectangle.Width = 2;

        // The last ones notified are the first ones of the notifications before
        Assert.Equal(["-Width", "-Area", "-Summary", "+Summary", "+Area", "+Width"], events);
    }

    [Fact]
    public void SeveralPropertiesNotifyInReverseOrderAfterTheChange()
    {
        var rectangle = CreateRecorded();

        rectangle.Resize(2, 3);

        Assert.Equal(["-Width", "-Area", "-Summary", "-Height", "+Height", "+Summary", "+Area", "+Width"], events);
    }

    [Fact]
    public void SettingTheSameValueNotifiesNothing()
    {
        var rectangle = CreateRecorded();

        rectangle.Width = 0;
        rectangle.Height = 0;

        Assert.Empty(events);
    }

    [Fact]
    public void AChangeNeedsAPropertyName()
    {
        Assert.Throws<ArgumentOutOfRangeException>(new Rectangle(new ViewModelServiceProvider()).SetNothing);
    }

    [Fact]
    public void TheNotificationsGoThroughTheDispatcher()
    {
        var dispatcher = new RecordingDispatcher();
        var rectangle = new Rectangle(new ViewModelServiceProvider([dispatcher]));
        rectangle.Width = 1;
        // Nobody listens: no need to wait for the dispatcher
        Assert.Equal(0, dispatcher.Invocations);

        var inDispatcher = false;
        rectangle.PropertyChanged += (_, _) => inDispatcher = dispatcher.IsInvoking;
        rectangle.Width = 2;

        Assert.True(inDispatcher);
    }

    [Fact]
    public void ADestroyedViewModelRefusesToBeUsed()
    {
        var rectangle = new Rectangle(new ViewModelServiceProvider());
        rectangle.Use();

        rectangle.Destroy();

        Assert.Throws<ObjectDisposedException>(rectangle.Use);
    }

    private Rectangle CreateRecorded()
    {
        var rectangle = new Rectangle(new ViewModelServiceProvider());
        rectangle.PropertyChanging += (_, e) => events.Add("-" + e.PropertyName);
        rectangle.PropertyChanged += (_, e) => events.Add("+" + e.PropertyName);
        return rectangle;
    }
}
