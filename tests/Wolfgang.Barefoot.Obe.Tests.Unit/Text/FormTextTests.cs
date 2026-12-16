using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Text;

/// <summary>
/// What the Vacation form shows back is read exactly, so the driver can check its choices
/// (Barefoot#85).
/// </summary>
public sealed class FormTextTests
{
    [Theory]
    [InlineData("Sunday, August 9, 2026", 2026, 8, 9)]
    [InlineData("Sunday, August 16, 2026", 2026, 8, 16)]
    [InlineData("Friday, January 1, 2027", 2027, 1, 1)]
    [InlineData("Tuesday, February 29, 2028", 2028, 2, 29)]
    [InlineData("Thursday, December 31, 2026", 2026, 12, 31)]
    public void TryParseCellLabel_when_the_label_is_a_day_reads_it(string text, int year, int month, int dayOfMonth)
    {
        Assert.True(FormText.TryParseCellLabel(text, out var day));
        Assert.Equal(new DateOnly(year, month, dayOfMonth), day);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Saturday, August 9, 2026")]
    [InlineData("Sunday, August 09, 2026")]
    [InlineData("Sunday, Aug 9, 2026")]
    [InlineData("Sunday, august 9, 2026")]
    [InlineData("Sunday August 9 2026")]
    [InlineData("Wednesday, February 30, 2028")]
    [InlineData("Sunday, August 32, 2026")]
    [InlineData("Sunday, August 9, 2026 ")]
    [InlineData("2026-08-09")]
    public void TryParseCellLabel_when_the_label_is_not_exactly_a_day_refuses_it(string? text)
    {
        Assert.False(FormText.TryParseCellLabel(text, out var day));
        Assert.Equal(default, day);
    }



    [Theory]
    [InlineData("PHILADELPHIA, PENNSYLVANIA(PA), USA (PHL)", "PHL")]
    [InlineData("NEWARK, NEW JERSEY(NJ), USA (EWR)", "EWR")]
    public void IsSuggestionFor_when_the_suggestion_ends_in_the_code_is_true(string text, string code)
    {
        Assert.True(FormText.IsSuggestionFor(text, code));
    }



    [Theory]
    [InlineData("PHILADELPHIA, PENNSYLVANIA(PA), USA (PHL)", "EWR")]
    [InlineData("PHILADELPHIA, PENNSYLVANIA(PA), USA (PHL)", "phl")]
    [InlineData("PHILADELPHIA, PENNSYLVANIA(PA), USA (PHL)", null)]
    [InlineData("PHILADELPHIA, PENNSYLVANIA(PA), USA", "PA")]
    [InlineData(null, "PHL")]
    public void IsSuggestionFor_when_the_suggestion_is_for_another_airport_is_false(string? text, string? code)
    {
        Assert.False(FormText.IsSuggestionFor(text, code));
    }
}
