using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// The columns of <see cref="Searches"/> as the locked list has them (DESIGN §12; Barefoot#73): the
/// stay, the window on two lines, the resorts and airports, the last run, the money and the status.
/// </summary>
public sealed class SearchesColumnsTests : ShellContext
{
    private static readonly SearchDefinition Recurring = new()
    {
        Name = "Winter",
        Brand = Brand.Sandals,
        NightCount = 7,
        AdultCount = 2,
        IncludeFlights = true,
        WindowKind = WindowKind.Recurring,
        RecurringFirstMonth = 2,
        RecurringFirstDay = 15,
        RecurringLastMonth = 3,
        RecurringLastDay = 16,
    };

    private static readonly SearchDefinition OneTime = new()
    {
        Name = "Anniversary",
        Brand = Brand.Sandals,
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.OneTime,
        FirstCheckIn = new DateOnly(2025, 10, 3),
        LastCheckIn = new DateOnly(2025, 10, 17),
    };



    [Fact]
    public void Render_when_the_list_is_shown_heads_the_columns_in_the_locked_order()
    {
        var page = Show(Search(Recurring));

        Assert.Equal
        (
            ["Name", "Window", "Resorts \u00b7 from", "Last run", "Cheapest", "Vs last", "Status", "Actions"],
            page.FindAll("th").Select(Text)
        );
    }



    [Fact]
    public void Render_when_a_search_repeats_every_year_shows_the_stay_and_the_window_on_two_lines_with_the_icon()
    {
        var page = Show(Search(Recurring));

        Assert.Equal("7 nights \u00b7 2 adults \u00b7 flights", Text(page.Find("td.searches-name .searches-stay")));
        var lines = page.FindAll("td.searches-window > div > div");
        Assert.Equal(["Feb 15 \u2013", "Mar 16"], lines.Select(Text));
        Assert.Equal("Feb 15 \u2013 Mar 16, every year", page.Find("td.searches-window > div").GetAttribute("title"));
        var icon = page.Find("td.searches-window [role=img]");
        Assert.Equal("Repeats every year", icon.GetAttribute("aria-label"));
        Assert.Equal("Repeats every year", icon.GetAttribute("title"));
        Assert.Empty(page.FindAll(".searches-passed"));
    }



    [Fact]
    public void Render_when_a_one_time_window_is_over_tags_it_passed_and_shows_no_icon()
    {
        var page = Show(Search(OneTime));

        Assert.Equal(["3 Oct 2025 \u2013", "17 Oct 2025"], page.FindAll("td.searches-window > div > div").Select(Text));
        Assert.Equal("passed", Text(page.Find("td.searches-window .searches-passed")));
        Assert.Empty(page.FindAll("td.searches-window [role=img]"));
    }



    [Fact]
    public void Render_when_a_one_time_window_is_ahead_shows_no_tag()
    {
        var page = Show(Search(OneTime with { LastCheckIn = new DateOnly(2030, 1, 1) }));

        Assert.Empty(page.FindAll(".searches-passed"));
    }



    [Fact]
    public void Render_when_a_search_has_no_window_and_no_places_shows_a_dash_for_each()
    {
        var page = Show(Search(Recurring with { WindowKind = WindowKind.NotSet }));

        Assert.Equal(SearchRowText.None, Text(page.Find("td.searches-window")));
        Assert.Equal(SearchRowText.None, Text(page.Find("td.searches-places")));
        Assert.Equal(SearchRowText.None, Text(page.Find("td.searches-last-run")));
    }



    [Fact]
    public void Render_when_a_search_names_places_lists_the_resorts_with_offline_in_words_and_then_the_airports()
    {
        var search = Search(Recurring) with
        {
            Resorts = [new SearchResortResponse("Alpha", IsOffline: false), new SearchResortResponse("Beta", IsOffline: true)],
            DepartureAirportCodes = ["XAA", "XBB"],
        };

        var page = Show(search);

        var lists = page.FindAll("td.searches-places ul");
        Assert.Equal(["Resorts", "Departure airports"], lists.Select(list => list.GetAttribute("aria-label")));
        Assert.Equal(["Alpha", "Beta \u00b7 offline"], lists[0].Children.Select(Text));
        Assert.Equal(["XAA", "XBB"], lists[1].Children.Select(Text));
        Assert.Equal("Beta \u00b7 offline", Text(page.Find(".searches-offline")));
    }



    [Fact]
    public void Render_when_a_search_leaves_from_no_airport_shows_only_the_resorts()
    {
        var search = Search(Recurring) with
        {
            Resorts = [new SearchResortResponse("Alpha", IsOffline: false)],
            DepartureAirportCodes = [],
        };

        Assert.Single(Show(search).FindAll("td.searches-places ul"));
    }



    [Fact]
    public void Render_when_a_search_ran_shows_the_date_and_the_outcome_as_a_pill()
    {
        var started = new DateTimeOffset(2026, 1, 12, 6, 12, 0, TimeSpan.Zero);
        var search = Search(Recurring) with { LastRun = new SearchLastRunResponse(null, started, RecentResultStatus.Incomplete, 7212m, -486m) };

        var page = Show(search);

        Assert.Equal("12 Jan 2026 \u00b7 Incomplete", Text(page.Find("td.searches-last-run")));
        Assert.Equal("Incomplete", Text(page.Find("td.searches-last-run .searches-pill.searches-warning")));
        Assert.Equal("-$486", Text(page.Find("td .searches-cheaper")));
        Assert.Equal("Active", Text(page.Find("td.searches-status .searches-pill")));
    }



    private IRenderedComponent<Searches> Show(SearchResponse search)
    {
        var clock = TestClock.Create();
        var json = JsonSerializer.Serialize(new Page<SearchResponse>([search], NextCursor: null, PreviousCursor: null, 0, 1), ContractsJson.Default.PageSearchResponse);
        var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, json));
        Services.AddSingleton<TimeProvider>(clock);
        Services.AddScoped(_ => ApiClient.ApiClient.Create(handler.Client(new Uri("https://api.example.com/")), new FixedTokenProvider("token"), clock));

        return Render<Searches>();
    }



    private static SearchResponse Search(SearchDefinition definition)
    {
        return new SearchResponse(Guid.NewGuid(), Guid.NewGuid(), SearchStatus.Active, 1, definition);
    }



    private static string Text(IElement element)
    {
        return element.TextContent.Trim();
    }
}
