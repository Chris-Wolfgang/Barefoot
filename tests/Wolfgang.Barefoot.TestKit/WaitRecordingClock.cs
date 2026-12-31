using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// A <see cref="FakeTimeProvider"/> that also records how long each timer asked of it is due to wait,
/// so a test can read the waits the code under test chose (a <see cref="Task.Delay(TimeSpan, TimeProvider)"/>
/// asks for one timer) without timing them against a clock that may have moved on. Ask
/// <see cref="TestClock.Recording"/> for one.
/// </summary>
public sealed class WaitRecordingClock : FakeTimeProvider
{
    private readonly ConcurrentQueue<TimeSpan> _waits = new();



    internal WaitRecordingClock(DateTimeOffset start)
        : base(start)
    {
    }



    /// <summary>The due time of every timer created on this clock, in the order they were asked for.</summary>
    public IReadOnlyList<TimeSpan> Waits => [.. _waits];



    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        _waits.Enqueue(dueTime);

        return base.CreateTimer(callback, state, dueTime, period);
    }
}
