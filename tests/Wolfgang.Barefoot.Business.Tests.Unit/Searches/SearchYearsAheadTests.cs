using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Searches;

/// <summary>
/// Saving, previewing and activating a search count how far ahead its check-in dates are from the
/// clock's today (Barefoot#896). Today is 2026-12-26, so the latest check-in is 2028-12-26.
/// </summary>
public sealed class SearchYearsAheadTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Resort = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Visibility Mine = Visibility.OnlyOf(Pat);

    private static readonly SearchDefinition Latest = new()
    {
        Name = "Two years out",
        Brand = Brand.Sandals,
        ResortIds = [Resort],
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.OneTime,
        FirstCheckIn = new DateOnly(2028, 12, 20),
        LastCheckIn = new DateOnly(2028, 12, 26),
    };

    private static readonly SearchDefinition TooFar = Latest with { LastCheckIn = new DateOnly(2028, 12, 27) };

    private readonly InMemorySearchStore _store = new();

    private readonly InMemoryUserStore _users = new();

    private readonly TimeProvider _clock = TestClock.AtUtc(2026, 12, 26, 12);



    public SearchYearsAheadTests()
    {
        _store.HoldResort(Resort, "AAR", "Alpha Example Resort");
        _users.Put
        (
            new StoredUser
            {
                Oid = Pat,
                DisplayName = "Example",
                Email = "someone@example.com",
                Role = UserRole.Editor,
                LastSeenUtc = TestClock.DefaultStart,
                DisclaimerVersionAccepted = Terms.CurrentVersion,
                DefaultAdultCount = 2,
                DefaultChildCount = 0,
                DefaultInfantCount = 0,
                Version = 1,
                ActiveSearchCount = 0,
            }
        );
    }



    [Fact]
    public async Task CreateAsync_when_the_last_check_in_is_two_years_ahead_stores_it()
    {
        var created = await Book().CreateAsync(Pat, Latest, Mine, CancellationToken.None);

        Assert.Equal(Latest.LastCheckIn, created.Definition.LastCheckIn);
    }



    [Fact]
    public async Task CreateAsync_when_the_last_check_in_is_further_ahead_refuses_it()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => Book().CreateAsync(Pat, TooFar, Mine, CancellationToken.None));

        Assert.Same(SearchErrors.WindowTooFarAhead, refused.Code);
        Assert.Equal("A check-in date is at most 2 years ahead; the last one, 2028-12-27, is after 2028-12-26.", refused.Message);
    }



    [Fact]
    public async Task UpdateAsync_when_the_last_check_in_moves_further_ahead_refuses_it()
    {
        var book = Book();
        var created = await book.CreateAsync(Pat, Latest, Mine, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => book.UpdateAsync(created.Id, created.Version, TooFar, Mine, CancellationToken.None));

        Assert.Same(SearchErrors.WindowTooFarAhead, refused.Code);
    }



    [Fact]
    public async Task ActivateAsync_when_a_stored_Draft_is_further_ahead_refuses_it()
    {
        var written = await _store.AddAsync(new NewSearch(Pat, TooFar, TestClock.DefaultStart), CancellationToken.None);
        var draft = written.Search!;

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => Lifecycle().ActivateAsync(draft.Id, draft.Version, Mine, CancellationToken.None)
        );

        Assert.Same(SearchErrors.WindowTooFarAhead, refused.Code);
    }



    [Fact]
    public async Task ActivateAsync_when_a_stored_Draft_is_two_years_ahead_makes_it_Active()
    {
        var written = await _store.AddAsync(new NewSearch(Pat, Latest, TestClock.DefaultStart), CancellationToken.None);
        var draft = written.Search!;

        var active = await Lifecycle().ActivateAsync(draft.Id, draft.Version, Mine, CancellationToken.None);

        Assert.Equal(SearchStatus.Active, active.Status);
    }



    [Fact]
    public async Task PreviewAsync_when_the_last_check_in_is_further_ahead_refuses_it()
    {
        var store = new InMemorySearchPreviewStore();
        var preview = new SearchPreview(store, new InMemoryRunMonitorStore(), new InMemorySettings(), _clock);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => preview.PreviewAsync(TooFar, CancellationToken.None));

        Assert.Same(SearchErrors.WindowTooFarAhead, refused.Code);
    }



    [Fact]
    public void Constructor_when_the_clock_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("clock", () => new SearchLifecycle(_store, new InMemoryIssueStore(), new InMemorySettings(), null!));
    }



    private SearchBook Book()
    {
        return new SearchBook(_store, _users, _clock);
    }



    private SearchLifecycle Lifecycle()
    {
        return new SearchLifecycle(_store, new InMemoryIssueStore(), new InMemorySettings(), _clock);
    }
}
