// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Collections.Specialized;
using Stride.Core.Diagnostics;
using Stride.Core.Presentation.Services;
using Stride.Core.Presentation.Tests.Helpers;
using Stride.Core.Presentation.ViewModel;
using Stride.Core.Presentation.ViewModels;

namespace Stride.Core.Presentation.Tests.ViewModels;

/// <summary>
/// The messages <see cref="LoggerViewModel"/> shows, and the ones it keeps past <see cref="LoggerViewModel.MaximumMessages"/>.
/// </summary>
public sealed class TestLoggerViewModel
{
    private const string Notice = "Older messages were removed.";

    // The messages arrive at once: no dispatcher thread, no delay
    private static LoggerViewModel CreateEmpty() => new(new ViewModelServiceProvider([new NullDispatcherService()])) { UpdateInterval = -1 };

    private static LoggerResult CreateLogger()
    {
        var logger = new LoggerResult();
        logger.ActivateLog(LogMessageType.Debug);
        return logger;
    }

    private static (LoggerViewModel ViewModel, LoggerResult Logger, List<NotifyCollectionChangedAction> Actions) Create(int maximum)
    {
        var logger = CreateLogger();
        var viewModel = CreateEmpty();
        viewModel.MaximumMessages = maximum;
        viewModel.MaximumMessagesNotice = Notice;
        viewModel.AddLogger(logger);
        var actions = new List<NotifyCollectionChangedAction>();
        viewModel.Messages.CollectionChanged += (_, e) => actions.Add(e.Action);
        return (viewModel, logger, actions);
    }

    private static IEnumerable<string> Texts(LoggerViewModel viewModel) => viewModel.Messages.Select(x => x.Text);

    [Fact]
    public void TheErrorsStayWhileOlderDetailsCanGo()
    {
        var (viewModel, logger, actions) = Create(10);

        logger.Error("the code doesn't build");
        for (var i = 0; i < 30; i++)
            logger.Verbose($"detail {i}");
        logger.Info("summary");

        var texts = Texts(viewModel).ToList();
        Assert.Equal(Notice, texts[0]);
        Assert.Equal("the code doesn't build", texts[1]);
        Assert.Equal("summary", texts[^1]);
        // The newest details stay, the oldest go
        Assert.Contains("detail 29", texts);
        Assert.DoesNotContain("detail 0", texts);
        Assert.InRange(viewModel.Messages.Count, 2, 10 + 1 + 10 / 10);
        // A trim is one reset, not one removal for each message
        Assert.DoesNotContain(NotifyCollectionChangedAction.Remove, actions);
    }

    [Fact]
    public void TheInfoGoesBeforeTheWarnings()
    {
        var (viewModel, logger, _) = Create(10);

        logger.Warning("first warning");
        for (var i = 0; i < 20; i++)
            logger.Info($"info {i}");

        var texts = Texts(viewModel).ToList();
        Assert.Equal("first warning", texts[1]);
        Assert.Contains("info 19", texts);
        Assert.DoesNotContain("info 0", texts);
    }

    [Fact]
    public void OnlyWarningsAndErrorsLeftGoOldestFirst()
    {
        var (viewModel, logger, _) = Create(10);

        for (var i = 0; i < 20; i++)
            logger.Warning($"warning {i}");

        var texts = Texts(viewModel).ToList();
        Assert.Equal(Notice, texts[0]);
        Assert.Contains("warning 19", texts);
        Assert.DoesNotContain("warning 0", texts);
        Assert.InRange(viewModel.Messages.Count, 2, 10 + 1 + 10 / 10);
    }

    [Fact]
    public void TheMessagesOfSeveralLoggersShowInTheirOrder()
    {
        var viewModel = CreateEmpty();
        var (first, second, removed) = (CreateLogger(), CreateLogger(), CreateLogger());
        viewModel.AddLogger(first);
        viewModel.AddLogger(second);
        viewModel.AddLogger(removed);
        viewModel.RemoveLogger(removed);

        first.Info("a");
        second.Info("b");
        removed.Info("not shown");
        first.Info("c");

        Assert.Equal(["a", "b", "c"], Texts(viewModel));

        viewModel.ClearMessages(first);
        Assert.Equal(["b"], Texts(viewModel));
    }

    [Fact]
    public void ALoggerCanBringItsPastMessagesOnce()
    {
        var logger = CreateLogger();
        logger.Info("past");
        var viewModel = CreateEmpty();

        viewModel.EnsureLoggerWithPast(logger);
        viewModel.EnsureLoggerWithPast(logger);
        viewModel.EnsureLogger(logger);
        logger.Info("new");

        Assert.Equal(["past", "new"], Texts(viewModel));
    }

    [Fact]
    public void ADestroyedViewModelLeavesItsLoggers()
    {
        var (viewModel, logger, actions) = Create(0);

        viewModel.Destroy();
        logger.Info("late");

        Assert.Empty(actions);
    }

    [Fact]
    public void OnlyTheMessagesOfTheMinimumLevelShow()
    {
        var (viewModel, logger, _) = Create(0);
        viewModel.MinLevel = LogMessageType.Warning;

        logger.Info("info");
        logger.Warning("warning");

        Assert.Equal(["warning"], Texts(viewModel));
    }

    [Fact]
    public void TheErrorAndWarningFlagsFollowTheMessagesShown()
    {
        var (viewModel, logger, _) = Create(0);

        logger.Info("info");
        Assert.Equal((false, false), (viewModel.HasWarnings, viewModel.HasErrors));
        logger.Warning("warning");
        Assert.Equal((true, false), (viewModel.HasWarnings, viewModel.HasErrors));
        logger.Fatal("crash");
        Assert.Equal((true, true), (viewModel.HasWarnings, viewModel.HasErrors));

        viewModel.ClearMessages();
        Assert.Equal((false, false), (viewModel.HasWarnings, viewModel.HasErrors));
    }

    [Fact]
    public void TheNewMessageFlagComesBackWithTheNextMessage()
    {
        var (viewModel, logger, _) = Create(0);

        logger.Info("first");
        Assert.True(viewModel.HasNewMessages);
        viewModel.ClearNewMessageFlagCommand.Execute();
        Assert.False(viewModel.HasNewMessages);
        logger.Info("second");
        Assert.True(viewModel.HasNewMessages);
    }

    [Fact]
    public void FlushShowsTheWaitingMessagesAtOnce()
    {
        var logger = CreateLogger();
        var dispatcher = new RecordingDispatcher();
        var viewModel = new LoggerViewModel(new ViewModelServiceProvider([dispatcher]), logger);
        logger.Info("first");
        logger.Info("second");
        Assert.Empty(viewModel.Messages);
        // One update for both
        Assert.Equal(1, dispatcher.Posted);

        viewModel.Flush();

        Assert.Equal(["first", "second"], Texts(viewModel));
        Assert.Equal(LoggerViewModel.DefaultUpdateInterval, viewModel.UpdateInterval);
    }
}
