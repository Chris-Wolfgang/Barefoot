using System.Globalization;
using CsCheck;
using Wolfgang.Barefoot.Obe.Flights;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Tests.Fuzz;

/// <summary>
/// The counts on the booking site (rooms left, stops, round trips listed) are read exactly or not at
/// all (DESIGN §3; Barefoot#84, Barefoot#85): every count the site writes reads back as itself, with
/// the singular only for 1, and no text makes a reader throw or read a count it does not show.
/// </summary>
public sealed class CountTextFuzzTests
{
    private static readonly Gen<int> AnyCount = Gen.OneOf(Gen.Int[0, 120], Gen.Int[0, int.MaxValue]);



    [Fact]
    public void TryParseRoomsLeft_when_given_any_count_the_site_writes_reads_it_back()
    {
        AnyCount.Where(count => count >= 1).Sample(count => AssertReadsBack(CountText.TryParseRoomsLeft, RoomsLeft(count), count), iter: FuzzRun.Iterations);
    }



    [Fact]
    public void TryParseStops_when_given_any_count_the_site_writes_reads_it_back()
    {
        AnyCount.Sample(count => AssertReadsBack(CountText.TryParseStops, Stops(count), count), iter: FuzzRun.Iterations);
    }



    [Fact]
    public void TryParseCount_when_given_any_count_the_site_writes_reads_it_back()
    {
        AnyCount.Sample(count => AssertReadsBack(FlightsPageText.TryParseCount, RoundTrips(count), count), iter: FuzzRun.Iterations);
    }



    [Fact]
    public void TryParseRoomsLeft_when_given_any_text_reads_only_what_the_site_would_write()
    {
        AnyText(RoomsLeft).Sample(text => AssertOnlyExact(CountText.TryParseRoomsLeft, RoomsLeft, text), iter: FuzzRun.Iterations);
    }



    [Fact]
    public void TryParseStops_when_given_any_text_reads_only_what_the_site_would_write()
    {
        AnyText(Stops).Sample(text => AssertOnlyExact(CountText.TryParseStops, Stops, text), iter: FuzzRun.Iterations);
    }



    [Fact]
    public void TryParseCount_when_given_any_text_reads_only_what_the_site_would_write()
    {
        AnyText(RoundTrips).Sample(text => AssertOnlyExact(FlightsPageText.TryParseCount, RoundTrips, text), iter: FuzzRun.Iterations);
    }



    private delegate bool Reader(string? text, out int count);



    private static string RoomsLeft(int count) => count == 1 ? "1 ROOM LEFT" : $"{Number(count)} ROOMS LEFT";



    private static string Stops(int count) => count == 1 ? "1 Stop" : $"{Number(count)} Stops";



    private static string RoundTrips(int count) =>
        count == 1 ? "1 ROUNDTRIP MATCHING YOUR PREFERENCES" : $"{Number(count)} ROUNDTRIPS MATCHING YOUR PREFERENCES";



    private static string Number(int count) => count.ToString(CultureInfo.InvariantCulture);



    /// <summary>
    /// Random text, and the site's text of any count with one character taken out, one put in, or
    /// the count written with a leading zero or past the largest whole number.
    /// </summary>
    private static Gen<string> AnyText(Func<int, string> form) =>
        Gen.OneOf
        (
            Gen.String[0, 40],
            AnyCount.Select(form),
            Gen.Select(AnyCount.Select(form), Gen.Int[0, 40], (text, at) => text.Remove(at % text.Length, 1)),
            Gen.Select(AnyCount.Select(form), Gen.Int[0, 40], Gen.Char["0123456789 Ss"], (text, at, added) => text.Insert(at % (text.Length + 1), added.ToString())),
            AnyCount.Select(count => "0" + form(count)),
            Gen.Long[(long)int.MaxValue + 1, long.MaxValue].Select(count => form(2).Replace("2", count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
        );



    private static void AssertReadsBack(Reader read, string text, int expected)
    {
        Assert.True(read(text, out var count), text);
        Assert.Equal(expected, count);
    }



    private static void AssertOnlyExact(Reader read, Func<int, string> form, string text)
    {
        if (read(text, out var count))
        {
            Assert.Equal(form(count), text);
        }
    }
}
