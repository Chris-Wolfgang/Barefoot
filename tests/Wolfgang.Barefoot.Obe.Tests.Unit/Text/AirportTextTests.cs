using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Text;

/// <summary>
/// An airport is a name and a three-letter code at the end; nothing else is a code (DESIGN §3;
/// Barefoot#84).
/// </summary>
public sealed class AirportTextTests
{
    [Theory]
    [InlineData("Philadelphia Intl Arpt (PHL)", "Philadelphia Intl Arpt", "PHL")]
    [InlineData("Miami Intl (MIA)", "Miami Intl", "MIA")]
    [InlineData("Douglas International Arpt (CLT)", "Douglas International Arpt", "CLT")]
    [InlineData("Springfield, STATE(ST) Regional (SGF)", "Springfield, STATE(ST) Regional", "SGF")]
    [InlineData("Kingston (Norman Manley) (KIN)", "Kingston (Norman Manley)", "KIN")]
    [InlineData("X (ABC)", "X", "ABC")]
    public void TryParse_when_the_text_ends_in_a_code_reads_the_name_and_the_code(string text, string name, string code)
    {
        Assert.True(AirportText.TryParse(text, out var readName, out var readCode));
        Assert.Equal(name, readName);
        Assert.Equal(code, readCode);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("(PHL)")]
    [InlineData(" (PHL)")]
    [InlineData("Philadelphia Intl Arpt")]
    [InlineData("Springfield, STATE(ST)")]
    [InlineData("Springfield (ST)")]
    [InlineData("Philadelphia Intl Arpt (PHLX)")]
    [InlineData("Philadelphia Intl Arpt (phl)")]
    [InlineData("Philadelphia Intl Arpt(PHL)")]
    [InlineData("Philadelphia Intl Arpt  (PHL)")]
    [InlineData("Philadelphia Intl Arpt (PHL) ")]
    [InlineData(" Philadelphia Intl Arpt (PHL)")]
    [InlineData("Philadelphia Intl Arpt (PHL) Flight operated by American Airlines")]
    [InlineData("Philadelphia Intl Arpt (P1L)")]
    public void TryParse_when_the_text_has_no_code_at_its_end_refuses_it(string? text)
    {
        Assert.False(AirportText.TryParse(text, out var name, out var code));
        Assert.Empty(name);
        Assert.Empty(code);
    }
}
