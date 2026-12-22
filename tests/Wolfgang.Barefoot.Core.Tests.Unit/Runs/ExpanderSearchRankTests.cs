using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Runs;

/// <summary>
/// Each lookup carries the place of the search that gives it its run order, so equal run orders run
/// in the order the searches were given (DESIGN §4; Barefoot#72).
/// </summary>
public sealed class ExpanderSearchRankTests
{
    private static readonly Guid MontegoBay = Id(1);

    private static readonly Guid Negril = Id(2);

    private static readonly Guid Gateway = Id(10);

    private static readonly Guid First = Id(100);

    private static readonly Guid Second = Id(101);

    private static readonly Guid Third = Id(102);

    private static readonly DateOnly March10 = new(2027, 3, 10);



    [Fact]
    public void Expand_when_searches_want_different_lookups_ranks_each_by_its_place()
    {
        var expansion = Expander.Expand
        (
            [
                Search(First, MontegoBay),
                Search(Second, Negril),
            ]
        );

        Assert.Equal([0, 1], expansion.Requests.Select(request => request.SearchRank));
    }



    [Fact]
    public void Expand_when_a_later_search_wants_the_same_lookup_at_the_same_run_order_keeps_the_first_rank()
    {
        var expansion = Expander.Expand
        (
            [
                Search(First, Negril),
                Search(Second, MontegoBay),
                Search(Third, MontegoBay),
            ]
        );

        Assert.Equal([0, 1], expansion.Requests.Select(request => request.SearchRank));
    }



    [Fact]
    public void Expand_when_a_later_search_wants_the_same_lookup_at_a_lower_run_order_keeps_the_first_rank()
    {
        var expansion = Expander.Expand
        (
            [
                Search(First, MontegoBay) with { RunOrder = 75 },
                Search(Second, MontegoBay) with { RunOrder = 25 },
            ]
        );

        var request = Assert.Single(expansion.Requests);
        Assert.Equal(0, request.SearchRank);
        Assert.Equal(75, request.RunOrder);
    }



    [Fact]
    public void Expand_when_a_later_search_wants_the_same_lookup_at_a_higher_run_order_takes_its_rank()
    {
        var expansion = Expander.Expand
        (
            [
                Search(First, Negril),
                Search(Second, MontegoBay) with { RunOrder = 25 },
                Search(Third, MontegoBay) with { RunOrder = 75 },
            ]
        );

        var request = expansion.Requests[1];
        Assert.Equal(2, request.SearchRank);
        Assert.Equal(75, request.RunOrder);
    }



    [Fact]
    public void Expand_when_a_search_is_given_in_two_parts_ranks_both_by_its_first()
    {
        var expansion = Expander.Expand
        (
            [
                Search(First, MontegoBay),
                Search(Second, Negril),
                Search(First, Negril) with { Window = new ResolvedWindow(March10.AddDays(1), March10.AddDays(1)) },
            ]
        );

        Assert.Equal([0, 1, 0], expansion.Requests.Select(request => request.SearchRank));
    }



    private static SearchToExpand Search(Guid id, Guid resort)
    {
        return new SearchToExpand
        {
            SearchId = id,
            Resorts = [new ExpandResort(resort, Gateway)],
            Window = new ResolvedWindow(March10, March10),
            NightCount = 7,
            AdultCount = 2,
            RunOrder = 50,
        };
    }



    private static Guid Id(int value)
    {
        return new Guid(value, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
