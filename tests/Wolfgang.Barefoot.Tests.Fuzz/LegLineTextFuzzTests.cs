using System.Globalization;
using CsCheck;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Tests.Fuzz;

/// <summary>
/// The lines of a flight leg (the flight, the cabin, the time and airport, the operating carrier)
/// are read exactly or not at all (DESIGN §3; Barefoot#84): every line the site writes reads back
/// as itself, and no text makes a reader throw or read what the line does not show.
/// </summary>
public sealed class LegLineTextFuzzTests
{
    private static readonly Gen<string> Words = Gen
        .String[Gen.Char["ABCDEFGHIJKLMNOPQRSTUVWXYZ abcdefghijklmnopqrstuvwxyz.&'-"], 1, 24]
        .Select(text => text.Trim())
        .Where(text => text.Length > 0);

    private static readonly Gen<int> FlightNumber = Gen.Int[1, 99_999];

    private static readonly Gen<char> FareCode = Gen.Char['A', 'Z'];

    private static readonly Gen<TimeOnly> AnyMinute = Gen.Int[0, 1439].Select(minutes => TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(minutes)));

    private static readonly Gen<string> AirportCode = Gen.String[Gen.Char['A', 'Z'], 3, 3];



    [Fact]
    public void TryParseFlight_when_given_any_carrier_and_number_reads_both_back()
    {
        Gen
            .Select(Words, FlightNumber)
            .Sample
            (
                (carrier, number) =>
                {
                    Assert.True(LegLineText.TryParseFlight(Flight(carrier, number), out var readCarrier, out var readNumber));
                    Assert.Equal(carrier, readCarrier);
                    Assert.Equal(number, readNumber);
                },
                iter: FuzzRun.Iterations
            );
    }



    [Fact]
    public void TryParseFlight_when_given_any_text_reads_only_a_flight_it_shows()
    {
        Damaged(Gen.Select(Words, FlightNumber, Flight)).Sample
        (
            text =>
            {
                if (LegLineText.TryParseFlight(text, out var carrier, out var number))
                {
                    Assert.Equal(Flight(carrier, number), text);
                }
            },
            iter: FuzzRun.Iterations
        );
    }



    [Fact]
    public void TryParseCabin_when_given_any_cabin_and_fare_code_reads_both_back()
    {
        Gen
            .Select(Words, FareCode)
            .Sample
            (
                (cabin, fare) =>
                {
                    Assert.True(LegLineText.TryParseCabin($"{cabin} ({fare})", out var readCabin, out var readFare));
                    Assert.Equal(cabin, readCabin);
                    Assert.Equal(fare.ToString(), readFare);
                },
                iter: FuzzRun.Iterations
            );
    }



    [Fact]
    public void TryParseCabin_when_given_any_text_reads_only_a_cabin_it_shows()
    {
        Damaged(Gen.Select(Words, FareCode, (cabin, fare) => $"{cabin} ({fare})")).Sample
        (
            text =>
            {
                if (LegLineText.TryParseCabin(text, out var cabin, out var fare))
                {
                    Assert.Equal($"{cabin} ({fare})", text);
                }
            },
            iter: FuzzRun.Iterations
        );
    }



    [Fact]
    public void TryParseTimeAndAirport_when_given_any_time_and_airport_reads_them_back()
    {
        Gen
            .Select(AnyMinute, Words, AirportCode)
            .Sample
            (
                (time, name, code) =>
                {
                    Assert.True(LegLineText.TryParseTimeAndAirport(TimeAndAirport(time, name, code), out var readTime, out var readName, out var readCode));
                    Assert.Equal(time, readTime);
                    Assert.Equal(name, readName);
                    Assert.Equal(code, readCode);
                },
                iter: FuzzRun.Iterations
            );
    }



    [Fact]
    public void TryParseTimeAndAirport_when_given_any_text_reads_only_an_airport_it_shows()
    {
        Damaged(Gen.Select(AnyMinute, Words, AirportCode, TimeAndAirport)).Sample
        (
            text =>
            {
                if (LegLineText.TryParseTimeAndAirport(text, out _, out var name, out var code))
                {
                    Assert.EndsWith($" {name} ({code})", text, StringComparison.Ordinal);
                }
            },
            iter: FuzzRun.Iterations
        );
    }



    [Fact]
    public void TryParseOperatedBy_when_given_any_carrier_reads_it_back()
    {
        Words.Sample
        (
            carrier =>
            {
                Assert.True(LegLineText.TryParseOperatedBy(OperatedBy(carrier), out var read));
                Assert.Equal(carrier, read);
            },
            iter: FuzzRun.Iterations
        );
    }



    [Fact]
    public void TryParseOperatedBy_when_given_any_text_reads_only_a_carrier_it_shows()
    {
        Damaged(Words.Select(OperatedBy)).Sample
        (
            text =>
            {
                if (LegLineText.TryParseOperatedBy(text, out var carrier))
                {
                    Assert.Equal(OperatedBy(carrier), text);
                }
            },
            iter: FuzzRun.Iterations
        );
    }



    private static string Flight(string carrier, int number) => $"{carrier} Flight # {number.ToString(CultureInfo.InvariantCulture)}";



    private static string TimeAndAirport(TimeOnly time, string name, string code) =>
        $"{time.ToString("hh:mm tt", CultureInfo.InvariantCulture)} {name} ({code})";



    private static string OperatedBy(string carrier) => $"Flight operated by {carrier} |";



    /// <summary>Random text, the given texts, and the given texts with one character taken out or put in.</summary>
    private static Gen<string> Damaged(Gen<string> texts) =>
        Gen.OneOf
        (
            Gen.String[0, 60],
            texts,
            Gen.Select(texts, Gen.Int[0, 80], (text, at) => text.Remove(at % text.Length, 1)),
            Gen.Select(texts, Gen.Int[0, 80], Gen.Char["()# |0A\n "], (text, at, added) => text.Insert(at % (text.Length + 1), added.ToString()))
        );
}
