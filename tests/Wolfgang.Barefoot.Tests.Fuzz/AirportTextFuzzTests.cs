using CsCheck;
using Wolfgang.Barefoot.Obe.Flights;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Tests.Fuzz;

/// <summary>
/// An airport is read as a name and a three-letter code, exactly or not at all, and the heading of
/// the Flights step names exactly two of them (DESIGN §3; Barefoot#84, Barefoot#85).
/// </summary>
public sealed class AirportTextFuzzTests
{
    private static readonly Gen<string> Code = Gen.String[Gen.Char['A', 'Z'], 3, 3];

    private static readonly Gen<string> Name = Gen
        .String[Gen.Char["ABCDEFGHIJKLMNOPQRSTUVWXYZ abcxyz,.'-"], 1, 30]
        .Select(text => text.Trim())
        .Where(text => text.Length > 0);

    private static readonly Gen<string> Airport = Gen.Select(Name, Code, (name, code) => $"{name} ({code})");

    private static readonly Gen<string> Heading = Gen.Select(Airport, Airport, (from, to) => $"{from} - {to}");



    [Fact]
    public void AirportText_when_given_any_name_and_code_reads_both_back()
    {
        Gen
            .Select(Name, Code)
            .Sample
            (
                (name, code) =>
                {
                    Assert.True(AirportText.TryParse($"{name} ({code})", out var readName, out var readCode));
                    Assert.Equal(name, readName);
                    Assert.Equal(code, readCode);
                },
                iter: FuzzRun.Iterations
            );
    }



    [Fact]
    public void AirportText_when_given_any_text_reads_only_a_name_and_a_code_it_shows()
    {
        Damaged(Airport).Sample
        (
            text =>
            {
                if (AirportText.TryParse(text, out var name, out var code))
                {
                    Assert.Equal($"{name} ({code})", text);
                    Assert.Equal(name.Trim(), name);
                    Assert.NotEmpty(name);
                }
            },
            iter: FuzzRun.Iterations
        );
    }



    [Fact]
    public void TryParseHeading_when_given_any_two_airports_reads_both_codes()
    {
        Gen
            .Select(Name, Code, Name, Code)
            .Sample
            (
                (fromName, from, toName, to) =>
                {
                    Assert.True(FlightsPageText.TryParseHeading($"{fromName} ({from}) - {toName} ({to})", out var departure, out var gateway));
                    Assert.Equal(from, departure);
                    Assert.Equal(to, gateway);
                },
                iter: FuzzRun.Iterations
            );
    }



    [Fact]
    public void TryParseHeading_when_given_any_text_reads_only_codes_it_shows_in_place()
    {
        Damaged(Heading).Sample
        (
            text =>
            {
                if (FlightsPageText.TryParseHeading(text, out var departure, out var gateway))
                {
                    Assert.Contains($" ({departure}) - ", text, StringComparison.Ordinal);
                    Assert.EndsWith($" ({gateway})", text, StringComparison.Ordinal);
                }
            },
            iter: FuzzRun.Iterations
        );
    }



    /// <summary>Random text, the given texts, and the given texts with one character taken out or put in.</summary>
    private static Gen<string> Damaged(Gen<string> texts) =>
        Gen.OneOf
        (
            Gen.String[0, 60],
            texts,
            Gen.Select(texts, Gen.Int[0, 80], (text, at) => text.Remove(at % text.Length, 1)),
            Gen.Select(texts, Gen.Int[0, 80], Gen.Char["() -A\n "], (text, at, added) => text.Insert(at % (text.Length + 1), added.ToString()))
        );
}
