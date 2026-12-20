using Bunit;
using Microsoft.JSInterop;
using Wolfgang.Barefoot.Web.Components.Readiness;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.Readiness;

/// <summary>
/// <see cref="AllowanceUsedUp"/>: when the site comes back, in UTC and in the time zone the browser
/// names (Barefoot#125, ADR 0001 §3).
/// </summary>
public sealed class AllowanceUsedUpTests : ShellContext
{
    private static readonly DateTimeOffset ResetsAt = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private const string InUtc =
        "Monthly free database allowance used up. The database is paused until 1 December 2026 00:00 UTC (12:00 AM 1 December, local time).";



    [Fact]
    public void Render_when_the_browser_names_its_zone_shows_the_reset_in_UTC_and_in_that_zone()
    {
        TimeZoneAnswers().SetResult("Asia/Tokyo");

        var page = RenderPage();

        page.WaitForAssertion
        (
            () => Assert.Equal
            (
                "Monthly free database allowance used up. The database is paused until 1 December 2026 00:00 UTC (9:00 AM 1 December, local time).",
                page.Find(".readiness-sentence").TextContent
            )
        );
        Assert.Equal("The site is paused", page.Find("h1").TextContent);
    }



    [Theory]
    [InlineData("Not/AZone")]
    [InlineData(null)]
    public void Render_when_the_browser_names_no_zone_this_server_knows_shows_UTC_as_local_time(string? name)
    {
        TimeZoneAnswers().SetResult(name);

        var page = RenderPage();

        page.WaitForAssertion(() => Assert.Equal(InUtc, page.Find(".readiness-sentence").TextContent));
    }



    [Fact]
    public void Render_when_the_browser_fails_shows_UTC_as_local_time()
    {
        TimeZoneAnswers().SetException(new JSException("No Intl."));

        var page = RenderPage();

        page.WaitForAssertion(() => Assert.Equal(InUtc, page.Find(".readiness-sentence").TextContent));
    }



    [Fact]
    public void Render_when_the_browser_has_not_answered_shows_no_sentence_yet()
    {
        TimeZoneAnswers();

        var page = RenderPage();

        Assert.Empty(page.Find(".readiness-sentence").TextContent);
    }



    [Fact]
    public void Retry_when_clicked_runs_the_callback()
    {
        var retried = 0;

        var page = Render<AllowanceUsedUp>
        (
            parameters => parameters
                .Add(used => used.ResetsAtUtc, ResetsAt)
                .Add(used => used.OnRetry, () => retried++)
        );
        page.Find("fluent-button").Click();

        Assert.Equal(1, retried);
    }



    private JSRuntimeInvocationHandler<string?> TimeZoneAnswers()
    {
        return JSInterop
            .SetupModule(AllowanceUsedUp.Module)
            .Setup<string?>(AllowanceUsedUp.TimeZoneFunction);
    }



    private IRenderedComponent<AllowanceUsedUp> RenderPage()
    {
        return Render<AllowanceUsedUp>(parameters => parameters.Add(used => used.ResetsAtUtc, ResetsAt));
    }
}
