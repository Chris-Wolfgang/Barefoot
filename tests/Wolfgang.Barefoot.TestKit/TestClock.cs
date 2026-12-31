using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// The one source of a clock for tests. A test asks here for a <see cref="FakeTimeProvider"/>,
/// passes it to the code under test and moves it with <see cref="FakeTimeProvider.Advance(TimeSpan)"/>,
/// so no test depends on the day or the time zone it happens to run in.
/// </summary>
/// <remarks>
/// Every clock made here uses UTC as its local time zone, whatever the machine is set to.
/// </remarks>
public static class TestClock
{
    /// <summary>
    /// Where a clock starts when the test does not care: Wednesday 14 January 2026, 12:00 UTC.
    /// Midweek and midday, so neither a date boundary nor a weekend is one tick away.
    /// </summary>
    public static readonly DateTimeOffset DefaultStart = new(2026, 1, 14, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The most real time <see cref="AdvanceUntilCompletedAsync(FakeTimeProvider, Task, TimeSpan)"/> waits for a call.
    /// </summary>
    public static readonly TimeSpan DriveLimit = TimeSpan.FromSeconds(30);



    /// <summary>
    /// A clock that starts at <see cref="DefaultStart"/>.
    /// </summary>
    public static FakeTimeProvider Create()
    {
        return new FakeTimeProvider(DefaultStart);
    }



    /// <summary>
    /// A clock that starts at <see cref="DefaultStart"/> and records the due time of every timer asked
    /// of it (<see cref="WaitRecordingClock.Waits"/>).
    /// </summary>
    public static WaitRecordingClock Recording()
    {
        return new WaitRecordingClock(DefaultStart);
    }



    /// <summary>
    /// A clock that starts at <paramref name="start"/>.
    /// </summary>
    /// <param name="start">The instant the clock first reports. Any offset is accepted; the clock reports it in UTC.</param>
    public static FakeTimeProvider At(DateTimeOffset start)
    {
        return new FakeTimeProvider(start.ToUniversalTime());
    }



    /// <summary>
    /// A clock that starts at the given UTC date and time of day.
    /// </summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month, 1 to 12.</param>
    /// <param name="day">The day of the month.</param>
    /// <param name="hour">The hour, 0 to 23. Midnight when omitted.</param>
    /// <param name="minute">The minute, 0 to 59.</param>
    /// <exception cref="ArgumentOutOfRangeException">The values do not name a real date and time.</exception>
    public static FakeTimeProvider AtUtc
    (
        int year,
        int month,
        int day,
        int hour = 0,
        int minute = 0
    )
    {
        return new FakeTimeProvider(new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero));
    }



    /// <summary>
    /// Moves <paramref name="clock"/> on by <paramref name="step"/> until <paramref name="call"/> is done,
    /// so each wait of the call on the clock passes. Gives up after <see cref="DriveLimit"/> of real time.
    /// </summary>
    /// <param name="clock">The clock the call waits on.</param>
    /// <param name="call">The call to drive. It is not awaited: the caller reads how it ended.</param>
    /// <param name="step">How far to move the clock each turn.</param>
    /// <exception cref="TimeoutException">The call is still running after <see cref="DriveLimit"/>.</exception>
    public static Task AdvanceUntilCompletedAsync
    (
        this FakeTimeProvider clock,
        Task call,
        TimeSpan step
    )
    {
#pragma warning disable VSTHRD003 // Driving the caller's call to its end is what this helper is for; it never awaits it.
        return clock.AdvanceUntilCompletedAsync(call, step, DriveLimit);
#pragma warning restore VSTHRD003
    }



    /// <summary>
    /// Moves <paramref name="clock"/> on by <paramref name="step"/> until <paramref name="call"/> is done,
    /// so each wait of the call on the clock passes. Gives up after <paramref name="limit"/> of real time,
    /// so a call that never ends fails the test instead of spinning until the job times out.
    /// </summary>
    /// <param name="clock">The clock the call waits on.</param>
    /// <param name="call">The call to drive. It is not awaited: the caller reads how it ended.</param>
    /// <param name="step">How far to move the clock each turn.</param>
    /// <param name="limit">The most real (not fake) time to wait for the call.</param>
    /// <exception cref="TimeoutException">The call is still running after <paramref name="limit"/>.</exception>
    public static async Task AdvanceUntilCompletedAsync
    (
        this FakeTimeProvider clock,
        Task call,
        TimeSpan step,
        TimeSpan limit
    )
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(call);

        var watch = Stopwatch.StartNew();

        while (!call.IsCompleted)
        {
            if (watch.Elapsed > limit)
            {
                throw new TimeoutException
                (
                    $"The call was still running after {limit} of real time and the clock moved to {clock.GetUtcNow():O}."
                );
            }

            clock.Advance(step);
            await Task.Yield();
        }
    }

}
