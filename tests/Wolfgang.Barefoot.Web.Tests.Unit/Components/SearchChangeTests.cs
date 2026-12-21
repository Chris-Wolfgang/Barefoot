using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="SearchChange"/>: what the page says while a change is made, once it is, and when it is not.
/// </summary>
public sealed class SearchChangeTests
{
    private static readonly SearchResponse Winter = new
    (
        Guid.NewGuid(),
        Guid.NewGuid(),
        SearchStatus.Draft,
        1,
        new SearchDefinition { Name = "Winter", Brand = Brand.Sandals, NightCount = 7, AdultCount = 2, WindowKind = WindowKind.Recurring }
    );



    [Fact]
    public void Activate_when_made_names_the_search_in_each_sentence()
    {
        var change = SearchChange.Activate(Winter);

        Assert.Equal
        (
            ("Activating \u201cWinter\u201d\u2026", "\u201cWinter\u201d is active.", "\u201cWinter\u201d was not activated."),
            (change.Doing, change.Done, change.Refused)
        );
    }



    [Fact]
    public void Delete_when_made_names_the_search_in_each_sentence()
    {
        var change = SearchChange.Delete(Winter);

        Assert.Equal
        (
            ("Deleting \u201cWinter\u201d\u2026", "\u201cWinter\u201d is deleted.", "\u201cWinter\u201d was not deleted."),
            (change.Doing, change.Done, change.Refused)
        );
    }
}
