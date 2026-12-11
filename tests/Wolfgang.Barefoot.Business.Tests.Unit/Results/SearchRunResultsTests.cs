using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Results;

/// <summary>
/// What a run found for one search is read for the Results screen and the Dashboard alike; a part
/// of a run that is not there, or not seen, is answered as nothing (DESIGN §12).
/// </summary>
public sealed class SearchRunResultsTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Mine = Guid.Parse("40000000-0000-4000-8000-000000000010");

    private static readonly Guid Run = Guid.Parse("50000000-0000-4000-8000-000000000001");

    private static readonly Guid Part = Guid.Parse("51000000-0000-4000-8000-000000000001");

    private readonly InMemoryResultStore _store = new();

    private readonly InMemoryDigestSource _source = new();



    [Fact]
    public async Task ReadAsync_when_there_is_no_such_part_answers_nothing()
    {
        var results = new SearchRunResults(_store, _source);

        Assert.Null(await results.ReadAsync(Part, Visibility.EveryOwner, CancellationToken.None));
    }



    [Fact]
    public async Task ReadAsync_when_the_run_holds_no_copy_of_the_search_answers_nothing()
    {
        _store.HoldSearch(Mine, Pat);
        _store.HoldRun(Mine, Run, new ResultRunResponse(Part, DateTimeOffset.UnixEpoch, RunStatus.Complete));
        var results = new SearchRunResults(_store, _source);

        Assert.Null(await results.ReadAsync(Part, Visibility.OnlyOf(Pat), CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new SearchRunResults(null!, _source));
        Assert.Throws<ArgumentNullException>("source", () => new SearchRunResults(_store, null!));
    }
}
