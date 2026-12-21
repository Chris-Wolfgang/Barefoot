using System.Text.RegularExpressions;
using Bunit;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.Web.Components.TermsOfUse;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.TermsOfUse;

/// <summary><see cref="TermsText"/>: the text people accept belongs to the version they accept.</summary>
public sealed class TermsTextTests : ShellContext
{
    /// <summary>
    /// The text of each version. When this test fails because the text changed, raise
    /// <see cref="Terms.CurrentVersion"/> and the date of <see cref="TermsText.Edition"/> with it, so people
    /// are asked again; only a correction nobody has to accept keeps the version.
    /// </summary>
    [Fact]
    public void Render_when_shown_is_the_text_of_the_version_in_force()
    {
        var text = Render<TermsText>()
            .FindAll("p")
            .Select(paragraph => Regex.Replace(paragraph.TextContent, @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(1)).Trim());

        Assert.Equal((1, "v1 · 2026-11-06"), (Terms.CurrentVersion, TermsText.Edition));
        Assert.Equal
        (
            [
                "Barefoot Vacation is an independent tool. It is not affiliated with, endorsed by or connected to Sandals Resorts International. "
                + "“Sandals” and “Beaches” are trademarks of their owner and appear here only to identify the resorts this tool searches.",
                "Prices are not quotes. Every price comes from the public booking site at the moment it was searched and can change at any time. "
                + "Book on the resort's own site; this tool never books, holds or pays for anything.",
                "Searches run on a schedule, not on demand. Your saved searches run about twice a week, politely, one lookup at a time. "
                + "After each run a digest is e-mailed to the address you signed in with, and to any other address set up for the search.",
                "Your data. You see only your own searches and results. Changes you make are recorded against your name. "
                + "The person who runs this site can see everything in order to run it. Nothing is shared with Sandals or anyone else.",
                "Personal, non-commercial use by invited people only. Use it in keeping with the booking site's terms.",
            ],
            text
        );
    }
}
