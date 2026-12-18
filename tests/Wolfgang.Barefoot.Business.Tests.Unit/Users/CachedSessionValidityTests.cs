using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Business.Users;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Users;

/// <summary>
/// Reading a person's <i>sessions valid after</i> instant through the instance's cache (ADR 0005).
/// The clock is a fake one, so the 30 seconds pass when a test says so.
/// </summary>
public sealed class CachedSessionValidityTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000003");

    private static readonly DateTimeOffset SignedOut = TestClock.DefaultStart.AddMinutes(-5);

    private readonly InMemoryUserStore _store = new();

    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly SessionCache _cache = new();

    private readonly CachedSessionValidity _validity;



    public CachedSessionValidityTests()
    {
        _validity = new CachedSessionValidity(_cache, _store, _clock);
    }



    [Fact]
    public void Constructor_when_the_cache_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("cache", () => new CachedSessionValidity(null!, _store, _clock));
    }



    [Fact]
    public void Constructor_when_the_store_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new CachedSessionValidity(_cache, null!, _clock));
    }



    [Fact]
    public void Constructor_when_the_clock_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("clock", () => new CachedSessionValidity(_cache, _store, null!));
    }



    [Fact]
    public async Task ValidAfterAsync_when_nobody_has_that_id_gives_null()
    {
        Assert.Null(await _validity.ValidAfterAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task ValidAfterAsync_when_nobody_signed_the_person_out_gives_null()
    {
        _store.Put(PatWith(null));

        Assert.Null(await _validity.ValidAfterAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task ValidAfterAsync_when_the_person_was_signed_out_gives_the_stored_instant()
    {
        _store.Put(PatWith(SignedOut));

        Assert.Equal(SignedOut, await _validity.ValidAfterAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task ValidAfterAsync_when_the_row_changes_within_the_lifetime_gives_the_cached_instant()
    {
        _store.Put(PatWith(null));
        await _validity.ValidAfterAsync(Pat, CancellationToken.None);

        _store.Put(PatWith(SignedOut));
        _clock.Advance(SessionCache.Lifetime - TimeSpan.FromTicks(1));

        Assert.Null(await _validity.ValidAfterAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task ValidAfterAsync_when_the_lifetime_has_passed_reads_the_row_again()
    {
        _store.Put(PatWith(null));
        await _validity.ValidAfterAsync(Pat, CancellationToken.None);

        _store.Put(PatWith(SignedOut));
        _clock.Advance(SessionCache.Lifetime);

        Assert.Equal(SignedOut, await _validity.ValidAfterAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task ValidAfterAsync_when_a_read_is_renewed_keeps_it_for_another_lifetime()
    {
        _store.Put(PatWith(null));
        await _validity.ValidAfterAsync(Pat, CancellationToken.None);
        _clock.Advance(SessionCache.Lifetime);
        await _validity.ValidAfterAsync(Pat, CancellationToken.None);

        _store.Put(PatWith(SignedOut));
        _clock.Advance(SessionCache.Lifetime - TimeSpan.FromTicks(1));

        Assert.Null(await _validity.ValidAfterAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task ValidAfterAsync_when_another_person_is_asked_for_reads_their_own_row()
    {
        _store.Put(PatWith(null));
        _store.Put(PatWith(SignedOut) with { Oid = Kim });
        await _validity.ValidAfterAsync(Pat, CancellationToken.None);

        Assert.Equal(SignedOut, await _validity.ValidAfterAsync(Kim, CancellationToken.None));
    }



    [Fact]
    public async Task ValidAfterAsync_when_another_reader_shares_the_cache_gives_its_read()
    {
        _store.Put(PatWith(null));
        await _validity.ValidAfterAsync(Pat, CancellationToken.None);

        var otherStore = new InMemoryUserStore();
        otherStore.Put(PatWith(SignedOut));
        var other = new CachedSessionValidity(_cache, otherStore, _clock);

        Assert.Null(await other.ValidAfterAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task ValidAfterAsync_when_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>
        (
            async () => await _validity.ValidAfterAsync(Pat, cancelled.Token)
        );
    }



    private static StoredUser PatWith(DateTimeOffset? sessionsValidAfterUtc)
    {
        return new StoredUser
        {
            Oid = Pat,
            DisplayName = "Pat Example",
            Email = "pat@example.com",
            Role = UserRole.Editor,
            LastSeenUtc = TestClock.DefaultStart,
            DefaultAdultCount = 2,
            DefaultChildCount = 0,
            DefaultInfantCount = 0,
            SessionsValidAfterUtc = sessionsValidAfterUtc,
            Version = 1,
            ActiveSearchCount = 0,
        };
    }
}
