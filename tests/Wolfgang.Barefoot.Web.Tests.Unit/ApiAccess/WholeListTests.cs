using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Web.ApiAccess;

namespace Wolfgang.Barefoot.Web.Tests.Unit.ApiAccess;

/// <summary>Reading every page of a list.</summary>
public sealed class WholeListTests
{
    [Fact]
    public async Task ReadAsync_when_the_list_has_more_pages_reads_them_all_in_order()
    {
        var asked = new List<PageRequest>();
        var pages = new Queue<Page<int>>
        (
            [
                new Page<int>([1, 2], "n1", PreviousCursor: null, 0, 3),
                new Page<int>([3], NextCursor: null, "p1", 2, 3),
            ]
        );

        var rows = await WholeList.ReadAsync
        (
            request =>
            {
                asked.Add(request);

                return Task.FromResult(pages.Dequeue());
            }
        );

        Assert.Equal([1, 2, 3], rows);
        Assert.Equal([new PageRequest(Size: 200), new PageRequest(After: "n1", Size: 200)], asked);
    }
}
