using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Searches;

/// <summary>
/// The answers a write to a stored search can give.
/// </summary>
public sealed class SearchWriteTests
{
    [Fact]
    public void Stored_when_given_the_search_answers_Stored_with_it_and_no_unknown_choice()
    {
        var search = new SearchResponse
        (
            Guid.NewGuid(),
            Guid.NewGuid(),
            SearchStatus.Active,
            1,
            new SearchDefinition
            {
                Name = "Winter trip",
                Brand = Brand.Sandals,
                NightCount = 7,
                AdultCount = 2,
                WindowKind = WindowKind.OneTime,
            }
        );

        var write = SearchWrite.Stored(search);

        Assert.Equal
        (
            new SearchWrite(SearchWriteOutcome.Stored, search, null, null),
            write
        );
    }



    [Fact]
    public void ChoiceUnknown_when_given_the_field_and_id_answers_ChoiceUnknown_with_them_and_no_search()
    {
        var choiceId = Guid.NewGuid();

        var write = SearchWrite.ChoiceUnknown("resortIds", choiceId);

        Assert.Equal
        (
            new SearchWrite(SearchWriteOutcome.ChoiceUnknown, null, "resortIds", choiceId),
            write
        );
    }
}
