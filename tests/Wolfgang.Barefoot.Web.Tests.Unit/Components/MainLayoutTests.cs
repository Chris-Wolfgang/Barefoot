using System.Collections;
using Bunit;
using Microsoft.AspNetCore.Components;
using Wolfgang.Barefoot.Web.Components.Layout;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="MainLayout"/>: the shell around every page — the name and tagline, the navigation, the
/// page, and the not-affiliated statement (DESIGN §12, ADR 0009 §4).
/// </summary>
public sealed class MainLayoutTests : ShellContext
{
    [Fact]
    public void Render_when_given_a_page_shows_it_inside_the_shell()
    {
        var layout = Render<MainLayout>(parameters => parameters.Add(shell => shell.Body, Text("The page body")));

        Assert.Contains("The page body", layout.Markup, StringComparison.Ordinal);
        Assert.Equal("Barefoot Vacation", layout.Find(".shell-product").TextContent);
        Assert.Equal("for Sandals & Beaches resorts", layout.Find(".shell-tagline").TextContent);
    }



    [Fact]
    public void Render_when_any_page_is_shown_carries_the_not_affiliated_statement()
    {
        var layout = Render<MainLayout>(parameters => parameters.Add(shell => shell.Body, Text("page")));

        Assert.Equal
        (
            "Barefoot Vacation is an independent tool and is not affiliated with or endorsed by Sandals Resorts International. "
            + "\u201cSandals\u201d and \u201cBeaches\u201d are trademarks of their owner and are used only to identify the resorts this tool searches. "
            + "Prices come from the public booking site and may change at any time.",
            layout.Find(".shell-footer").TextContent
        );
    }



    [Fact]
    public void Render_when_the_page_fails_keeps_the_shell_and_says_so_in_place()
    {
        var layout = Render<MainLayout>(parameters => parameters.Add(shell => shell.Body, FailingPage.Fragment));

        Assert.Equal
        (
            "Something went wrong on this page. The rest of the site still works; reload the page to try again.",
            layout.Find("[role=alert]").TextContent
        );
        Assert.NotEmpty(layout.FindAll("nav"));
    }



    [Fact]
    public void Render_when_interactive_sets_the_accent_following_the_system_mode()
    {
        Render<MainLayout>(parameters => parameters.Add(shell => shell.Body, Text("page")));

        var call = Assert.Single(JSInterop.Invocations, invocation => string.Equals(invocation.Identifier, "Blazor.theme.setBrandThemeFromSettings", StringComparison.Ordinal));
        var settings = Assert.IsAssignableFrom<IDictionary>(Assert.Single(call.Arguments));

        // No mode is the library's "follow the system".
        Assert.Equal("#05b2e8", settings["color"]);
        Assert.True(string.IsNullOrEmpty(settings["mode"]?.ToString()));
    }



    private static RenderFragment Text(string text)
    {
        return builder => builder.AddContent(0, text);
    }
}
