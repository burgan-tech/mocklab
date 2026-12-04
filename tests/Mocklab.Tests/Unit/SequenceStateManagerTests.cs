using Mocklab.Host.Services;

namespace Mocklab.Tests.Unit;

public class SequenceStateManagerTests
{
    [Fact]
    public void Indexes_advance_and_wrap_around()
    {
        var sut = new SequenceStateManager();

        var seen = Enumerable.Range(0, 7).Select(_ => sut.GetNextIndex(mockId: 1, totalItems: 3)).ToArray();

        Assert.Equal([0, 1, 2, 0, 1, 2, 0], seen);
    }

    [Fact]
    public void Counters_are_isolated_per_mock()
    {
        var sut = new SequenceStateManager();
        sut.GetNextIndex(1, 3);
        sut.GetNextIndex(1, 3);

        Assert.Equal(0, sut.GetNextIndex(2, 3));
        Assert.Equal(2, sut.GetNextIndex(1, 3));
    }

    [Fact]
    public void Reset_restarts_a_single_mock_and_ResetAll_restarts_everything()
    {
        var sut = new SequenceStateManager();
        sut.GetNextIndex(1, 3);
        sut.GetNextIndex(2, 3);

        sut.Reset(1);
        Assert.Equal(0, sut.GetNextIndex(1, 3));
        Assert.Equal(1, sut.GetNextIndex(2, 3));

        sut.ResetAll();
        Assert.Equal(0, sut.GetNextIndex(1, 3));
        Assert.Equal(0, sut.GetNextIndex(2, 3));
    }

    [Fact]
    public void Zero_items_always_yields_index_zero()
    {
        var sut = new SequenceStateManager();

        Assert.Equal(0, sut.GetNextIndex(1, 0));
        Assert.Equal(0, sut.GetNextIndex(1, 0));
    }

    [Fact]
    public void Concurrent_calls_each_get_a_distinct_turn()
    {
        var sut = new SequenceStateManager();
        const int steps = 4, rounds = 500;
        var served = new int[steps];

        Parallel.For(0, steps * rounds, _ => Interlocked.Increment(ref served[sut.GetNextIndex(1, steps)]));

        // With a lost update some step is served more often than the others.
        Assert.All(served, count => Assert.Equal(rounds, count));
    }
}
