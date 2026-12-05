using System.Collections.Concurrent;

namespace StartFlowBridge.Input;

internal sealed class KeyboardEventBuffer
{
    private readonly ConcurrentQueue<BufferedKeyEvent> _events = new();
    private readonly int _maximum;
    private int _count;

    public KeyboardEventBuffer(int maximum)
    {
        _maximum = maximum > 0 ? maximum : throw new ArgumentOutOfRangeException(nameof(maximum));
    }

    public int Count => Volatile.Read(ref _count);

    public bool TryEnqueue(BufferedKeyEvent keyEvent)
    {
        var count = Interlocked.Increment(ref _count);
        if (count > _maximum)
        {
            Interlocked.Decrement(ref _count);
            return false;
        }

        _events.Enqueue(keyEvent);
        return true;
    }

    public int DrainTo(ICollection<BufferedKeyEvent> destination)
    {
        var drained = 0;
        while (_events.TryDequeue(out var keyEvent))
        {
            Interlocked.Decrement(ref _count);
            destination.Add(keyEvent);
            drained++;
        }

        return drained;
    }

    public void Clear()
    {
        while (_events.TryDequeue(out _))
        {
            Interlocked.Decrement(ref _count);
        }
    }
}
