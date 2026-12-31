namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class TestClockTests
{
    [Fact]
    public void Create_when_called_starts_at_the_default_instant()
    {
        var clock = TestClock.Create();

        Assert.Equal(TestClock.DefaultStart, clock.GetUtcNow());
    }



    [Fact]
    public void Create_when_called_starts_on_a_midweek_midday()
    {
        var now = TestClock
            .Create()
            .GetUtcNow();

        Assert.Equal(DayOfWeek.Wednesday, now.DayOfWeek);
        Assert.Equal(12, now.Hour);
        Assert.Equal(TimeSpan.Zero, now.Offset);
    }



    [Fact]
    public void Create_when_called_uses_utc_as_the_local_time_zone()
    {
        var clock = TestClock.Create();

        Assert.Equal(TimeSpan.Zero, clock.LocalTimeZone.BaseUtcOffset);
        Assert.Equal(clock.GetUtcNow(), clock.GetLocalNow());
    }



    [Fact]
    public void Create_when_called_twice_returns_independent_clocks()
    {
        var first = TestClock.Create();
        var second = TestClock.Create();

        first.Advance(TimeSpan.FromDays(1));

        Assert.Equal(TestClock.DefaultStart.AddDays(1), first.GetUtcNow());
        Assert.Equal(TestClock.DefaultStart, second.GetUtcNow());
    }



    [Fact]
    public void At_when_given_a_utc_instant_starts_there()
    {
        var start = new DateTimeOffset(2027, 3, 1, 6, 30, 15, TimeSpan.Zero);

        var clock = TestClock.At(start);

        Assert.Equal(start, clock.GetUtcNow());
    }



    [Fact]
    public void At_when_given_an_instant_with_an_offset_reports_the_same_instant_in_utc()
    {
        var start = new DateTimeOffset(2027, 3, 1, 1, 0, 0, TimeSpan.FromHours(-5));

        var now = TestClock
            .At(start)
            .GetUtcNow();

        Assert.Equal(start, now);
        Assert.Equal(TimeSpan.Zero, now.Offset);
        Assert.Equal(6, now.Hour);
    }



    [Fact]
    public void AtUtc_when_given_only_a_date_starts_at_midnight_utc()
    {
        var clock = TestClock.AtUtc(2026, 12, 31);

        Assert.Equal
        (
            new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero),
            clock.GetUtcNow()
        );
    }



    [Fact]
    public void AtUtc_when_given_a_time_of_day_starts_at_that_time()
    {
        var clock = TestClock.AtUtc(2026, 12, 31, 23, 59);

        Assert.Equal
        (
            new DateTimeOffset(2026, 12, 31, 23, 59, 0, TimeSpan.Zero),
            clock.GetUtcNow()
        );
    }



    [Fact]
    public void AtUtc_when_given_a_date_that_does_not_exist_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TestClock.AtUtc(2026, 2, 30));
    }



    [Fact]
    public async Task AdvanceUntilCompletedAsync_when_the_call_waits_on_the_clock_moves_it_on_until_the_call_is_done()
    {
        var clock = TestClock.Create();
        var call = Task.Delay(TimeSpan.FromMinutes(5), clock);

        await clock.AdvanceUntilCompletedAsync(call, TimeSpan.FromMinutes(1));

        Assert.True(call.IsCompletedSuccessfully);
        Assert.Equal(TestClock.DefaultStart.AddMinutes(5), clock.GetUtcNow());
    }



    [Fact]
    public async Task AdvanceUntilCompletedAsync_when_the_call_is_already_done_leaves_the_clock_alone()
    {
        var clock = TestClock.Create();

        await clock.AdvanceUntilCompletedAsync(Task.CompletedTask, TimeSpan.FromMinutes(1));

        Assert.Equal(TestClock.DefaultStart, clock.GetUtcNow());
    }



    [Fact]
    public async Task AdvanceUntilCompletedAsync_when_the_call_never_ends_throws_after_the_limit()
    {
        var clock = TestClock.Create();
        var never = new TaskCompletionSource();

        await Assert.ThrowsAsync<TimeoutException>
        (
#pragma warning disable VSTHRD003 // The test owns this never-ending call; handing it to the helper is what is under test.
            () => clock.AdvanceUntilCompletedAsync(never.Task, TimeSpan.FromMinutes(1), TimeSpan.FromMilliseconds(50))
#pragma warning restore VSTHRD003
        );
    }



    [Fact]
    public async Task AdvanceUntilCompletedAsync_when_given_no_clock_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            () => TestClock.AdvanceUntilCompletedAsync(null!, Task.CompletedTask, TimeSpan.FromMinutes(1))
        );
    }



    [Fact]
    public async Task AdvanceUntilCompletedAsync_when_given_no_call_throws()
    {
        var clock = TestClock.Create();

        await Assert.ThrowsAsync<ArgumentNullException>
        (
            () => clock.AdvanceUntilCompletedAsync(null!, TimeSpan.FromMinutes(1))
        );
    }



    [Fact]
    public void Recording_when_called_starts_at_the_default_instant_with_no_waits()
    {
        var clock = TestClock.Recording();

        Assert.Equal(TestClock.DefaultStart, clock.GetUtcNow());
        Assert.Empty(clock.Waits);
    }



    [Fact]
    public async Task Recording_when_timers_are_asked_for_lists_each_due_time_in_order_and_still_fires_them()
    {
        var clock = TestClock.Recording();

        var delay = Task.Delay(TimeSpan.FromSeconds(3), clock);
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(500), clock);
        clock.Advance(TimeSpan.FromSeconds(3));
        await delay;

        Assert.Equal([TimeSpan.FromSeconds(3), TimeSpan.FromMilliseconds(500)], clock.Waits);
        Assert.True(stop.IsCancellationRequested);
    }
}
