using System.Collections.Concurrent;

namespace Mocklab.Host.Services;

/// <summary>
/// In-memory implementation of sequence state management.
/// Counters live in this singleton's memory only; read-and-advance is serialized with a lock.
/// State is lost on application restart by design — sequences reset on deploy.
/// </summary>
public class SequenceStateManager : ISequenceStateManager
{
    private readonly ConcurrentDictionary<int, int> _counters = new();

    public int GetNextIndex(int mockId, int totalItems)
    {
        if (totalItems <= 0) return 0;

        // Read-and-advance must be one step: two concurrent requests would otherwise read the same index and
        // serve the same step twice. ConcurrentDictionary's update delegates are not atomic, hence the lock.
        lock (_counters)
        {
            // The modulo also covers a counter left over from a longer sequence.
            var index = _counters.GetValueOrDefault(mockId) % totalItems;
            _counters[mockId] = (index + 1) % totalItems;
            return index;
        }
    }

    public void Reset(int mockId)
    {
        lock (_counters)
            _counters.TryRemove(mockId, out _);
    }

    public void ResetAll()
    {
        lock (_counters)
            _counters.Clear();
    }
}
