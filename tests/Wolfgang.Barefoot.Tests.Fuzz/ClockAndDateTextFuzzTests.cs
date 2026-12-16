using System.Globalization;
using CsCheck;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Tests.Fuzz;

/// <summary>
/// The times and dates on an itinerary card are read exactly or not at all (DESIGN §3;
/// Barefoot#84): every time and date the site writes reads back as itself, and no text makes a
/// reader throw or read a value the text does not show.
/// </summary>
public sealed class ClockAndDateTextFuzzTests
{
    private static readonly Gen<TimeOnly> AnyMinute = Gen.Int[0, 1439].Select(minutes => TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(minutes)));

    private static readonly Gen<string> AnyClockText = Gen.OneOf
    (
        Gen.String[0, 12],
        Gen.String[Gen.Char["0123456789: AMP"], 0, 10],
        Gen.Select(AnyMinute, Gen.Int[0, 3], (time, form) => ClockForms(time)[form]),
        Gen.Select(AnyMinute, Gen.Int[0, 3], (time, form) => ClockForms(time)[form]).SelectMany(Damaged)
    );

    private static readonly Gen<DateOnly> AnyDay = Gen.Date.Select(DateOnly.FromDateTime);

    private static readonly Gen<string> AnyDateText = Gen.OneOf
    (
        Gen.String[0, 40],
        Gen.Select(AnyDay, Gen.Bool, DateForm),
        Gen.Select(AnyDay, Gen.Bool, DateForm).SelectMany(Damaged),
        Gen.Select(AnyDay, Gen.Int[1, 6], (day, shift) => DateForm(day, overnight: false).Replace
        (
            day.DayOfWeek.ToString(),
            ((DayOfWeek)(((int)day.DayOfWeek + shift) % 7)).ToString(),
            StringComparison.Ordinal
        ))
    );



    [Fact]
    public void ClockText_when_given_any_minute_in_each_form_the_site_writes_reads_it_back()
    {
        AnyMinute.Sample
        (
            time =>
            {
                foreach (var text in ClockForms(time))
                {
                    Assert.True(ClockText.TryParse(text, out var read), text);
                    Assert.Equal(time, read);
                }
            },
            iter: FuzzRun.Iterations
        );
    }



    [Fact]
    public void ClockText_when_given_any_text_reads_only_a_form_the_site_writes()
    {
        AnyClockText.Sample
        (
            text =>
            {
                if (ClockText.TryParse(text, out var time))
                {
                    Assert.Contains(text, ClockForms(time));
                }
            },
            iter: FuzzRun.Iterations
        );
    }



    [Fact]
    public void FlightDateText_when_given_any_day_as_the_site_writes_it_reads_it_back()
    {
        Gen
            .Select(AnyDay, Gen.Bool)
            .Sample
            (
                (day, overnight) =>
                {
                    Assert.True(FlightDateText.TryParse(DateForm(day, overnight), out var read, out var readOvernight));
                    Assert.Equal(day, read);
                    Assert.Equal(overnight, readOvernight);
                },
                iter: FuzzRun.Iterations
            );
    }



    [Fact]
    public void FlightDateText_when_given_any_text_reads_only_what_the_site_would_write()
    {
        AnyDateText.Sample
        (
            text =>
            {
                if (FlightDateText.TryParse(text, out var day, out var overnight))
                {
                    Assert.Equal(DateForm(day, overnight), text);
                }
            },
            iter: FuzzRun.Iterations
        );
    }



    private static string[] ClockForms(TimeOnly time)
    {
        var bare = time.ToString("h:mm", CultureInfo.InvariantCulture);
        var padded = time.ToString("hh:mm", CultureInfo.InvariantCulture);
        var half = time.Hour < 12 ? "AM" : "PM";

        return [$"{bare} {half}", $"{bare}{half}", $"{padded} {half}", $"{padded}{half}"];
    }



    /// <summary>The text with one character taken out, or one put in from the characters these texts use.</summary>
    private static Gen<string> Damaged(string text) =>
        Gen.OneOf
        (
            Gen.Int[0, text.Length - 1].Select(at => text.Remove(at, 1)),
            Gen.Select(Gen.Int[0, text.Length], Gen.Char["0123456789:, -APMSunday"], (at, added) => text.Insert(at, added.ToString()))
        );



    private static string DateForm(DateOnly day, bool overnight)
    {
        var text = day.ToString("dddd, MMM dd, yyyy", CultureInfo.InvariantCulture);

        return overnight ? text + " - Overnight Flight" : text;
    }
}
