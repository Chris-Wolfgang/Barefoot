using CsCheck;
using Wolfgang.Barefoot.Business.Settings;

namespace Wolfgang.Barefoot.Tests.Fuzz;

/// <summary>
/// A setting's value is stored as text (ADR 0011 §3). Every value must read back as itself, and no
/// text, however odd, may make a codec throw: the text comes from a table an operator can edit.
/// </summary>
public sealed class SettingCodecFuzzTests
{
    private static readonly Gen<string> AnyText = Gen.OneOf
    (
        Gen.String[0, 24],
        Gen.String[Gen.Char["0123456789-+.,:eE TZ[]\"\\truefals"], 0, 24]
    );



    [Fact]
    public void Parse_when_given_the_text_of_a_whole_number_gives_the_number_back()
    {
        Gen.Int.Sample(value => AssertReadsBack(SettingCodec.Integer, value), iter: FuzzRun.Iterations);
        Gen.Long.Sample(value => AssertReadsBack(SettingCodec.Long, value), iter: FuzzRun.Iterations);
    }



    [Fact]
    public void Parse_when_given_the_text_of_a_finite_number_gives_the_number_back()
    {
        Gen
            .Long
            .Select(BitConverter.Int64BitsToDouble)
            .Where(double.IsFinite)
            .Sample(value => AssertReadsBack(SettingCodec.Number, value), iter: FuzzRun.Iterations);
    }



    [Fact]
    public void Parse_when_given_the_text_of_a_true_or_false_gives_it_back()
    {
        Gen.Bool.Sample(value => AssertReadsBack(SettingCodec.Boolean, value), iter: FuzzRun.Iterations);
    }



    [Fact]
    public void Parse_when_given_the_text_of_a_string_gives_the_string_back()
    {
        Gen.String.Sample(value => AssertReadsBack(SettingCodec.Text, value), iter: FuzzRun.Iterations);
    }



    [Fact]
    public void Parse_when_given_the_text_of_a_length_of_time_gives_it_back()
    {
        Gen
            .Long
            .Select(TimeSpan.FromTicks)
            .Sample(value => AssertReadsBack(SettingCodec.Duration, value), iter: FuzzRun.Iterations);
    }



    [Fact]
    public void Parse_when_given_the_text_of_an_instant_gives_it_back()
    {
        Gen
            .Long[DateTimeOffset.MinValue.UtcTicks, DateTimeOffset.MaxValue.UtcTicks]
            .Select(ticks => new DateTimeOffset(ticks, TimeSpan.Zero))
            .Sample(value => AssertReadsBack(SettingCodec.Instant, value), iter: FuzzRun.Iterations);
    }



    [Fact]
    public void Parse_when_given_the_text_of_a_list_of_strings_gives_the_list_back()
    {
        Gen
            .String
            .Array[0, 5]
            .Sample
            (
                value =>
                {
                    var (ok, list) = SettingCodec.TextList.Parse(SettingCodec.TextList.Format(value));

                    Assert.True(ok);
                    Assert.Equal(value, list);
                },
                iter: FuzzRun.Iterations
            );
    }



    [Fact]
    public void Parse_when_given_any_text_does_not_throw()
    {
        AnyText.Sample
        (
            text =>
            {
                _ = SettingCodec.Boolean.Parse(text);
                _ = SettingCodec.Integer.Parse(text);
                _ = SettingCodec.Long.Parse(text);
                _ = SettingCodec.Number.Parse(text);
                _ = SettingCodec.Duration.Parse(text);
                _ = SettingCodec.Instant.Parse(text);
                _ = SettingCodec.TextList.Parse(text);

                Assert.Equal((true, text), SettingCodec.Text.Parse(text));
            },
            iter: FuzzRun.Iterations
        );
    }



    private static void AssertReadsBack<T>(SettingCodec<T> codec, T value)
        where T : notnull
    {
        Assert.Equal((true, value), codec.Parse(codec.Format(value)));
    }
}
