using System.IO.Pipelines;
using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary><see cref="Results"/>: the rows of a run, their order and their pages (Barefoot#95).</summary>
public sealed class ResultsRowsTests : ResultsContext
{
    [Fact]
    public void Rows_when_the_run_is_opened_are_the_matches_of_the_digest_filters_the_cheapest_total_first()
    {
        var page = Open(Spring);

        Assert.Equal([$"results/{Latest}/summary", $"results/{Latest}?scope=0&sort=totalAmount"], Asked.Skip(3));
        Assert.Equal("totalAmount", Picker<string>(page, "Sort").Value);
        Assert.Equal(["totalAmount", "roomAmount", "checkIn", "resortName"], Picker<string>(page, "Sort").Items!);
        Assert.Equal("Showing 1\u20131 of 1", page.Find(".results-showing").TextContent);
    }



    [Fact]
    public void Rows_when_no_run_is_chosen_are_not_asked_for()
    {
        var page = Open(Spring, "nonsense");

        Assert.DoesNotContain(Asked, path => path.StartsWith("results/", StringComparison.Ordinal));
        Assert.Empty(page.FindComponents<FluentSelect<string, string>>());
    }



    [Fact]
    public void Rows_when_they_cannot_be_read_leave_the_pickers_and_retry_asks_again()
    {
        Answer = path => path.StartsWith("results/", StringComparison.Ordinal)
            ? Problem(HttpStatusCode.NotFound, "run.not_found", "There is no such run.")
            : Healthy(path);

        var page = Open(Spring);

        Assert.Equal("There is no such run.", page.Find(".results-failure").TextContent);
        Assert.Equal(Latest.ToString(), Picker<ResultRunResponse>(page, "Run").Value);

        Answer = Healthy;
        Button(page, "Retry").Click();

        Assert.Single(RowTexts(page));
    }



    [Fact]
    public void Rows_when_shown_give_the_room_its_prices_its_flights_and_the_total()
    {
        var full = Option("Club Room", 4918m) with
        {
            RegularAmount = 6410m,
            Promotion = "$1,500 off",
            Flights = [new ResultFlightsResponse(Guid.NewGuid(), "PHL", 612m, 1048m, 36), new ResultFlightsResponse(Guid.NewGuid(), "EWR", 688m, 688m, 1)],
            TotalAmount = 5530m,
        };
        Rows = new Page<ResultRowResponse>([full, Option("Plain Room", 5000m), Option("Same Room", 5100m) with { RegularAmount = 5100m }], null, null, 0, 3);

        var page = Open(Spring);

        Assert.Equal
        (
            [
                "Grande St. Lucian Wed 24 Feb 2027 \u00b7 7 nights | Club Room Club \u00b7 Beachfront | Regular $6,410 $4,918 $1,500 off | PHL $612 \u2013 $1,048 \u00b7 36 options EWR $688 \u00b7 1 option | $5,530",
                "Grande St. Lucian Wed 24 Feb 2027 \u00b7 7 nights | Plain Room Club \u00b7 Beachfront | $5,000 | \u2014 | $5,000 room only",
                "Grande St. Lucian Wed 24 Feb 2027 \u00b7 7 nights | Same Room Club \u00b7 Beachfront | $5,100 | \u2014 | $5,100 room only",
            ],
            RowTexts(page)
        );
        Assert.Equal("$6,410", page.Find("s").TextContent);
        Assert.Equal("Room options", page.Find("[role=region]").GetAttribute("aria-label"));
    }



    [Fact]
    public void Rows_when_a_resort_was_offline_end_with_a_row_for_it()
    {
        OfflineResorts.Add("Halcyon Beach");

        var page = Open(Spring);

        Assert.Equal(2, RowTexts(page).Count);
        Assert.Equal("Halcyon Beach Resort offline | No rooms looked up this run", RowTexts(page)[^1]);
    }



    [Fact]
    public void Rows_when_only_offline_resorts_are_left_have_no_pages()
    {
        OfflineResorts.Add("Halcyon Beach");
        Rows = new Page<ResultRowResponse>([], null, null, 0, 0);

        var page = Open(Spring);

        Assert.Equal(["Halcyon Beach Resort offline | No rooms looked up this run"], RowTexts(page));
        Assert.Empty(page.FindAll(".results-showing"));
        Assert.Empty(page.FindAll(".results-empty"));
        Assert.DoesNotContain(page.FindAll("fluent-button"), button => string.Equals(button.TextContent.Trim(), "Next", StringComparison.Ordinal));
    }



    [Fact]
    public void Rows_when_the_run_found_nothing_are_replaced_by_a_sentence()
    {
        Rows = new Page<ResultRowResponse>([], null, null, 0, 0);

        var page = Open(Spring);

        Assert.Equal("This run found no rooms.", page.Find(".results-empty").TextContent);
        Assert.Empty(page.FindAll("table"));
    }



    [Fact]
    public async Task Next_when_clicked_keeps_the_sort_and_asks_for_the_rows_alone()
    {
        OfflineResorts.Add("Halcyon Beach");
        Rows = new Page<ResultRowResponse>([Option("First", 1m)], "n1", null, 0, 2);
        var page = Open(Spring);
        Assert.Single(RowTexts(page));
        Assert.True(Button(page, "Previous").HasAttribute("disabled"));

        await ChooseAsync<string>(page, "Sort", "checkIn");

        Assert.Equal($"results/{Latest}?scope=0&sort=checkIn", Asked[^1]);
        Assert.Equal("checkIn", Picker<string>(page, "Sort").Value);

        Rows = new Page<ResultRowResponse>([Option("Second", 2m)], null, "p1", 1, 2);
        Button(page, "Next").Click();

        Assert.Equal($"results/{Latest}?scope=0&after=n1&sort=checkIn", Asked[^1]);
        Assert.Equal(7, Asked.Count);
        Assert.Equal(2, RowTexts(page).Count);
        Assert.True(Button(page, "Next").HasAttribute("disabled"));

        Button(page, "Previous").Click();

        Assert.Equal($"results/{Latest}?scope=0&before=p1&sort=checkIn", Asked[^1]);
    }



    [Fact]
    public async Task Sort_when_cleared_goes_back_to_the_cheapest_total()
    {
        var page = Open(Spring);
        await ChooseAsync<string>(page, "Sort", "roomAmount");

        await ChooseAsync<string>(page, "Sort", value: null);

        Assert.Equal($"results/{Latest}?scope=0&sort=totalAmount", Asked[^1]);
    }



    [Fact]
    public async Task Run_when_chosen_is_shown_from_its_first_page_in_the_same_order()
    {
        Rows = new Page<ResultRowResponse>([Option("First", 1m)], "n1", null, 0, 2);
        var page = Open(Spring);
        await ChooseAsync<string>(page, "Sort", "roomAmount");
        Button(page, "Next").Click();
        var asked = Asked.Count;

        await ChooseAsync<ResultRunResponse>(page, "Run", Earlier.ToString());

        Assert.Equal([$"results/{Earlier}/summary", $"results/{Earlier}?scope=0&sort=roomAmount"], Asked.Skip(asked));
    }



    [Fact]
    public async Task Run_when_changed_before_the_last_answer_came_shows_only_the_newer_one()
    {
        var older = new Pipe();
        Answer = path => path.StartsWith($"results/{Latest}?", StringComparison.Ordinal)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(older.Reader.AsStream()) }
            : Healthy(path);
        var page = Open(Spring);
        Assert.Equal("Loading the results\u2026", page.Find("[role=status]").TextContent);

        Rows = new Page<ResultRowResponse>([Option("Newer", 1m)], null, null, 0, 1);
        Services.GetRequiredService<NavigationManager>().NavigateTo("results?run=" + Earlier);
        page.WaitForAssertion(() => Assert.Contains("Newer", page.Markup, StringComparison.Ordinal));

        var late = new Page<ResultRowResponse>([Option("Older", 1m)], null, null, 0, 1);
        await older.Writer.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(late, ContractsJson.Default.PageResultRowResponse), CancellationToken.None);
        await older.Writer.CompleteAsync();

        for (var turn = 0; turn < 5; turn++)
        {
            await page.InvokeAsync(() => { });
        }

        Assert.Contains("Newer", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Older", page.Markup, StringComparison.Ordinal);
    }
}
