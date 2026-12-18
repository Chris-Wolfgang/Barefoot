using System.Net;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// <c>listVocabulary</c>, through the real <see cref="Wolfgang.Barefoot.ApiClient.ApiClient"/> to the
/// real host and a database (ADR 0010 §5): one page of the room vocabulary values at a time.
/// </summary>
public sealed class VocabularyContractTests
{
    [Fact]
    public async Task ListVocabularyAsync_when_paged_with_its_cursors_gives_every_matching_value_once()
    {
        await using var host = await SeededAsync();
        var client = host.Client();

        var first = await client.ReferenceData.ListVocabularyAsync(kind: null, "e", new PageRequest(Size: 2), CancellationToken.None);
        var second = await client.ReferenceData.ListVocabularyAsync(kind: null, "e", new PageRequest(After: first.NextCursor, Size: 2), CancellationToken.None);
        var back = await client.ReferenceData.ListVocabularyAsync(kind: null, "e", new PageRequest(Before: second.PreviousCursor, Size: 2), CancellationToken.None);

        Assert.Equal(["Butler", "Garden view"], first.Items.Select(value => value.Value));
        Assert.Equal(["Oceanview"], second.Items.Select(value => value.Value));
        Assert.Equal((3, 2), (second.TotalCount, second.FirstItemIndex));
        Assert.Equal(first.Items, back.Items);
    }



    [Fact]
    public async Task ListVocabularyAsync_when_a_kind_is_named_gives_its_values_only()
    {
        await using var host = await SeededAsync();
        var client = host.Client();

        var views = await client.ReferenceData.ListVocabularyAsync(VocabularyKind.RoomView, find: null, new PageRequest(), CancellationToken.None);

        Assert.Equal(["Garden view", "Oceanview"], views.Items.Select(value => value.Value));
        Assert.All(views.Items, value => Assert.Equal(VocabularyKind.RoomView, value.Kind));
    }



    [Fact]
    public async Task ListVocabularyAsync_when_the_cursor_is_from_another_vocabulary_throws_400_bad_request()
    {
        await using var host = await SeededAsync();
        var client = host.Client();
        var views = await client.ReferenceData.ListVocabularyAsync(VocabularyKind.RoomView, find: null, new PageRequest(Size: 1), CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ApiCallException>(() => client.ReferenceData.ListVocabularyAsync(VocabularyKind.RoomLevel, find: null, new PageRequest(After: views.NextCursor, Size: 1), CancellationToken.None));

        Assert.Equal((HttpStatusCode.BadRequest, PageErrors.Malformed.Name), (refused.Status, refused.Problem?.Code));
    }



    private static async Task<ContractHost> SeededAsync()
    {
        var host = await ContractHost.StartAsync();

        await host.ChangeDatabaseAsync
        (
            context => context.VocabularyValues.AddRange
            (
                Value(VocabularyKind.RoomView, "Oceanview"),
                Value(VocabularyKind.RoomLevel, "Butler"),
                Value(VocabularyKind.RoomView, "Garden view"),
                Value(VocabularyKind.RoomLevel, "Club")
            )
        );

        return host;
    }



    private static VocabularyValue Value(VocabularyKind kind, string text)
    {
        return new VocabularyValue
        {
            Id = Guid.NewGuid(),
            Kind = kind,
            Value = text,
            FirstSeenUtc = ContractHost.Today,
            LastSeenUtc = ContractHost.Today,
        };
    }
}
