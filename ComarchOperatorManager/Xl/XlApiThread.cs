using System.Collections.Concurrent;

namespace ComarchOperatorManager.Xl;

/// <summary>
/// A single-STA-thread pump. XL-API is a native, single-threaded library: the session
/// opened by XLLogin has to be used and closed from the very same thread, otherwise it
/// returns random errors or takes the process down.
/// </summary>
public sealed class XlApiThread : IDisposable
{
    private readonly BlockingCollection<Action> _queue = new();
    private readonly Thread _thread;

    public XlApiThread()
    {
        _thread = new Thread(Pump)
        {
            Name = "XL-API",
            IsBackground = true,
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    private void Pump()
    {
        foreach (var work in _queue.GetConsumingEnumerable())
            work();
    }

    public Task<T> Run<T>(Func<T> work)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

        if (_queue.IsAddingCompleted)
        {
            completion.SetException(new ObjectDisposedException(nameof(XlApiThread)));
            return completion.Task;
        }

        _queue.Add(() =>
        {
            try { completion.SetResult(work()); }
            catch (Exception ex) { completion.SetException(ex); }
        });

        return completion.Task;
    }

    public Task Run(Action work) => Run<object?>(() => { work(); return null; });

    public void Dispose()
    {
        if (_queue.IsAddingCompleted)
            return;

        _queue.CompleteAdding();
        _thread.Join(TimeSpan.FromSeconds(10));
        _queue.Dispose();
    }
}
