using Fili.Peguwire.Common;

namespace Fili.Peguwire.UnitTests;

/// <summary>Runs posts at once; delayed actions wait in <see cref="Due"/> until a test fires them.</summary>
internal sealed class InlineDispatcher : IUiDispatcher
{
    public List<(TimeSpan Delay, Action Action, Cancel Handle)> Due { get; } = [];

    public void Post(Action action) => action();

    public IDisposable PostAfter(TimeSpan delay, Action action)
    {
        var handle = new Cancel();
        Due.Add((delay, action, handle));
        return handle;
    }

    /// <summary>Runs every delayed action not cancelled, once.</summary>
    public int FireDue()
    {
        var due = Due.ToList();
        Due.Clear();
        var fired = 0;
        foreach (var (_, action, handle) in due.Where(d => !d.Handle.Cancelled))
        {
            action();
            fired++;
        }

        return fired;
    }

    public sealed class Cancel : IDisposable
    {
        public bool Cancelled { get; private set; }
        public void Dispose() => Cancelled = true;
    }
}

/// <summary>Holds every post in <see cref="Posted"/> until a test runs them; delayed actions never run.</summary>
internal sealed class QueuedDispatcher(List<Action> posted) : IUiDispatcher
{
    public List<Action> Posted { get; } = posted;

    public void Post(Action action) => Posted.Add(action);

    public IDisposable PostAfter(TimeSpan delay, Action action) => new InlineDispatcher.Cancel();
}
