using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Web.ApiAccess;

namespace Wolfgang.Barefoot.Web.Tests.Unit.ApiAccess;

/// <summary><see cref="AllPages"/>: a list read whole, a page after the other.</summary>
public sealed class AllPagesTests
{
    [Fact]
    public async Task Read_when_the_list_has_more_pages_asks_for_each_and_keeps_the_order()
    {
        var asked = new List<PageRequest>();
        var pages = new Queue<Page<int>>([new Page<int>([1, 2], "n1", PreviousCursor: null, 0, 3), new Page<int>([3], NextCursor: null, "p1", 2, 3)]);

        var all = await AllPages.ReadAsync
        (
            request =>
            {
                asked.Add(request);

                return Task.FromResult(pages.Dequeue());
            }
        );

        Assert.Equal([1, 2, 3], all);
        Assert.Equal([new PageRequest(Size: 200), new PageRequest(After: "n1", Size: 200)], asked);
    }
}
