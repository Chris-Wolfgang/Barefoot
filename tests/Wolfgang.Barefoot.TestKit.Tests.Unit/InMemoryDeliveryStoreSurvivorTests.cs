using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryDeliveryStoreSurvivorTests
{
    private static readonly Guid Missing = Guid.Parse("71000000-0000-4000-8000-000000000009");

    private readonly InMemoryDeliveryStore _store = new();



    [Fact]
    public async Task ListAsync_when_the_cursor_carries_no_instant_refuses_with_the_real_store_sentence()
    {
        var unreadable = new PageQuery
        (
            DigestLists.NewestFirst,
            25,
            new PageCursor
            {
                Sort = DigestLists.NewestFirst.Text,
                IsBefore = false,
                SortValue = "yesterday",
                RowId = Missing,
                FirstItemIndex = 0,
                TotalCount = 1,
            }
        );

        var thrown = await Assert.ThrowsAsync<ArgumentException>
        (
            "query",
            () => _store.ListAsync(Visibility.EveryOwner, new DigestFilter(), unreadable, CancellationToken.None)
        );

        Assert.StartsWith("The cursor does not carry an instant.", thrown.Message, StringComparison.Ordinal);
    }



    [Fact]
    public void StatusOf_when_the_delivery_was_never_held_names_it_in_the_refusal()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => _store.StatusOf(Missing));

        Assert.Equal($"There is no delivery {Missing}.", thrown.Message);
    }
}
