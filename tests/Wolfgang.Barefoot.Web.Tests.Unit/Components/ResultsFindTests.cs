using Bunit;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary><see cref="Results"/>: the find box over the rows of a run (Barefoot#95).</summary>
public sealed class ResultsFindTests : ResultsContext
{
    [Fact]
    public void Find_when_typed_asks_only_once_it_is_submitted()
    {
        var page = Open(Spring);
        var asked = Asked.Count;

        Type(page, " Swim up ");

        Assert.Equal(asked, Asked.Count);

        page.Find("form").Submit();

        Assert.Equal([$"results/{Latest}?scope=1&find=Swim%20up&sort=totalAmount"], Asked.Skip(asked));
        Assert.Equal("submit", Button(page, "Find").GetAttribute("type"));
        Assert.Equal("Find by resort or room", page.FindComponent<FluentTextInput>().Instance.Label);
    }



    [Fact]
    public async Task Find_when_submitted_is_kept_by_the_sort_the_pages_and_another_run()
    {
        Rows = new Page<ResultRowResponse>([Option("Club Room", 1m)], "n1", "p1", 1, 3);
        var page = Open(Spring);
        Find(page, "club");

        await ChooseAsync<string>(page, "Sort", "checkIn");
        Assert.Equal($"results/{Latest}?scope=1&find=club&sort=checkIn", Asked[^1]);

        Button(page, "Next").Click();
        Assert.Equal($"results/{Latest}?scope=1&find=club&after=n1&sort=checkIn", Asked[^1]);

        Find(page, "suite");
        Assert.Equal($"results/{Latest}?scope=1&find=suite&sort=checkIn", Asked[^1]);

        await ChooseAsync<ResultRunResponse>(page, "Run", Earlier.ToString());
        Assert.Equal($"results/{Earlier}?scope=1&find=suite&sort=checkIn", Asked[^1]);
    }



    [Fact]
    public void Search_when_changed_forgets_the_text()
    {
        var page = Open(Spring);
        Find(page, "club");

        page.Render(parameters => parameters.Add(results => results.SearchId, Autumn));

        Assert.Equal($"results/{Latest}?scope=1&sort=totalAmount", Asked[^1]);
        Assert.True(string.IsNullOrEmpty(page.FindComponent<FluentTextInput>().Instance.Value));
        Assert.Equal(Autumn.ToString(), Picker<SearchResponse>(page, "Search name").Value);
    }



    [Fact]
    public void Clear_when_nothing_matches_shows_every_row_again()
    {
        OfflineResorts.Add("Halcyon Beach");
        var every = Rows;
        var page = Open(Spring);
        Rows = new Page<ResultRowResponse>([], null, null, 0, 0);
        Find(page, "nowhere");

        Assert.Equal("Nothing this run found matches \u201cnowhere\u201d.", page.Find(".results-no-match").TextContent);
        Assert.Empty(page.FindAll(".results-empty"));
        Assert.Empty(page.FindAll("table"));

        Rows = every;
        Button(page, "Clear the text").Click();

        Assert.Equal($"results/{Latest}?scope=1&sort=totalAmount", Asked[^1]);
        Assert.Equal(2, RowTexts(page).Count);
        Assert.True(string.IsNullOrEmpty(page.FindComponent<FluentTextInput>().Instance.Value));
    }



    [Fact]
    public void Find_when_blank_asks_for_every_row()
    {
        var page = Open(Spring);

        Find(page, "  ");

        Assert.Equal($"results/{Latest}?scope=1&sort=totalAmount", Asked[^1]);
    }



    [Fact]
    public void Find_when_it_names_an_offline_resort_keeps_its_row_alone()
    {
        OfflineResorts.AddRange(["Halcyon Beach", "Regency La Toc"]);
        Rows = new Page<ResultRowResponse>([], null, null, 0, 0);
        var page = Open(Spring);

        Find(page, "halcyon");

        Assert.Equal(["Halcyon Beach Resort offline | No rooms looked up this run"], RowTexts(page));
        Assert.Empty(page.FindAll(".results-no-match"));
    }



    private static void Find(IRenderedComponent<Results> page, string text)
    {
        Type(page, text);
        page.Find("form").Submit();
    }



    private static void Type(IRenderedComponent<Results> page, string text)
    {
        page.Find("fluent-text-input").Change(text);
    }
}
