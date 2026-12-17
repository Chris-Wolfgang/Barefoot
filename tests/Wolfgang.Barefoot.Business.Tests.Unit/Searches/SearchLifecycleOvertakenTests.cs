using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Searches;

/// <summary>
/// A search that another session edits after it was read and before its status is written is not
/// activated: the write is refused, as a request on a stale version is.
/// </summary>
public sealed class SearchLifecycleOvertakenTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Resort = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private readonly InMemorySearchStore _store = new();



    public SearchLifecycleOvertakenTests()
    {
        _store.HoldResort(Resort, "AAR", "Alpha Example Resort");
    }



    [Fact]
    public async Task ActivateAsync_when_the_search_is_edited_after_it_was_read_is_refused_and_stays_a_Draft()
    {
        var written = await _store.AddAsync(new NewSearch(Pat, Complete("Winter"), TestClock.DefaultStart), CancellationToken.None);
        var draft = written.Search!;
        var settings = new EditsMeanwhile
        (
            () => _store.UpdateAsync(draft.Id, draft.Version, Complete("Winter trip"), Visibility.EveryOwner, CancellationToken.None)
        );
        var lifecycle = new SearchLifecycle(_store, settings);

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => lifecycle.ActivateAsync(draft.Id, draft.Version, Visibility.OnlyOf(Pat), CancellationToken.None)
        );

        var stored = await _store.FindAsync(draft.Id, Visibility.EveryOwner, CancellationToken.None);
        Assert.Same(PreconditionErrors.Failed, thrown.Code);
        Assert.Equal(SearchStatus.Draft, stored?.Status);
    }



    private static SearchDefinition Complete(string name)
    {
        return new SearchDefinition
        {
            Name = name,
            Brand = Brand.Sandals,
            ResortIds = [Resort],
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.OneTime,
            FirstCheckIn = new DateOnly(2027, 1, 10),
            LastCheckIn = new DateOnly(2027, 1, 20),
        };
    }



    /// <summary>The settings, read after another session edited the search.</summary>
    private sealed class EditsMeanwhile(Func<Task<SearchWrite>> meanwhile) : ISettings
    {
        private readonly InMemorySettings _settings = new();



        public async ValueTask<T> GetAsync<T>(SettingKey<T> key, CancellationToken cancellationToken)
            where T : notnull
        {
            await meanwhile();

            return await _settings.GetAsync(key, cancellationToken);
        }
    }
}
