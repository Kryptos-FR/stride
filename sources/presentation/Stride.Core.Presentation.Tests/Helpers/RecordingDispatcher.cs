// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Stride.Core.Presentation.Services;

namespace Stride.Core.Presentation.Tests.Helpers;

/// <summary>
/// A dispatcher that runs the actions at once, except the posted ones, which it only counts.
/// </summary>
internal sealed class RecordingDispatcher : IDispatcherService
{
    private readonly IDispatcherService inner = new NullDispatcherService();
    private int depth;

    public int Invocations { get; private set; }

    public int Posted { get; private set; }

    public bool IsInvoking => depth > 0;

    public void Invoke(Action callback)
    {
        ++Invocations;
        ++depth;
        callback();
        --depth;
    }

    public Task InvokeAsync(Action callback, CancellationToken token = default)
    {
        ++Posted;
        return Task.CompletedTask;
    }

    public bool CheckAccess() => inner.CheckAccess();

    public void EnsureAccess(bool inDispatcherThread = true) => inner.EnsureAccess(inDispatcherThread);

    public TResult Invoke<TResult>(Func<TResult> callback) => inner.Invoke(callback);

    public Task<TResult> InvokeAsync<TResult>(Func<TResult> callback, CancellationToken token = default) => inner.InvokeAsync(callback, token);

    public Task InvokeTask(Func<Task> task, CancellationToken token = default) => inner.InvokeTask(task, token);

    public Task<TResult> InvokeTask<TResult>(Func<Task<TResult>> task, CancellationToken token = default) => inner.InvokeTask(task, token);

    public Task LowPriorityInvokeAsync(Action callback, CancellationToken token = default) => inner.LowPriorityInvokeAsync(callback, token);
}
