using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// A cursor for the list of digests whose sort value is not an instant is refused with a sentence
/// that says so (ADR 0006 §5). On SQLite.
/// </summary>
public sealed class DeliveryStoreCursorMessageTests
{
    [Fact]
    public async Task ListAsync_when_the_cursor_holds_no_instant_says_so()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();
        var store = new DeliveryStore(context);
        var unreadable = new PageQuery
        (
            DigestLists.NewestFirst,
            25,
            new PageCursor
            {
                Sort = DigestLists.NewestFirst.Text,
                IsBefore = false,
                SortValue = "yesterday",
                RowId = Guid.Parse("00000000-0000-4000-8000-000000000061"),
                FirstItemIndex = 0,
                TotalCount = 4,
            }
        );

        var thrown = await Assert.ThrowsAsync<ArgumentException>
        (
            "query",
            () => store.ListAsync(Visibility.EveryOwner, new DigestFilter(), unreadable, CancellationToken.None)
        );

        Assert.StartsWith("The cursor does not carry an instant.", thrown.Message, StringComparison.Ordinal);
    }
}
