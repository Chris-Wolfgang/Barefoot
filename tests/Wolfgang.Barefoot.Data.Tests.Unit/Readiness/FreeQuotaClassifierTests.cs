using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Readiness;

public sealed class FreeQuotaClassifierTests
{
    private const string NoMessage = "a text no failure has";



    [Fact]
    public void DefaultErrorNumbers_when_read_are_the_one_number_of_ADR_0001()
    {
        Assert.Equal([42119], FreeQuotaClassifier.DefaultErrorNumbers);
    }



    [Fact]
    public void DefaultMessagePattern_when_read_is_the_pattern_of_ADR_0001()
    {
        Assert.Equal("monthly free allowance|free limit", FreeQuotaClassifier.DefaultMessagePattern);
    }



    [Fact]
    public void Constructor_when_the_error_numbers_are_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new FreeQuotaClassifier(null!, NoMessage, NoNumbers));
    }



    [Fact]
    public void Constructor_when_the_pattern_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new FreeQuotaClassifier([], null!, NoNumbers));
    }



    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("(")]
    public void Constructor_when_the_pattern_is_empty_or_not_a_regular_expression_throws_ArgumentException(string pattern)
    {
        Assert.ThrowsAny<ArgumentException>(() => new FreeQuotaClassifier([], pattern, NoNumbers));
    }



    [Theory]
    [InlineData("(?=free)limit")]
    [InlineData(@"(a)\1")]
    [InlineData("(?>a+)b")]
    public void Constructor_when_the_pattern_needs_backtracking_throws_ArgumentException_naming_the_pattern(string pattern)
    {
        var refused = Assert.Throws<ArgumentException>(() => new FreeQuotaClassifier([], pattern, NoNumbers));

        Assert.Equal("messagePattern", refused.ParamName);
        Assert.IsType<NotSupportedException>(refused.InnerException);
    }



    [Fact]
    public void IsExhausted_when_the_failure_is_null_throws_ArgumentNullException()
    {
        var classifier = Default();

        Assert.Throws<ArgumentNullException>(() => classifier.IsExhausted(null!));
    }



    [Theory]
    [InlineData("This database has reached its monthly free allowance and is paused.")]
    [InlineData("MONTHLY FREE ALLOWANCE")]
    [InlineData("The free limit of the database was reached.")]
    public void IsExhausted_when_a_message_matches_the_pattern_whatever_its_case_is_true(string message)
    {
        Assert.True(Default().IsExhausted(new InvalidOperationException(message)));
    }



    [Theory]
    [InlineData("A network-related or instance-specific error occurred.")]
    [InlineData("Login failed for user 'someone'.")]
    [InlineData("monthly allowance")]
    public void IsExhausted_when_no_message_matches_and_no_error_has_a_number_is_false(string message)
    {
        Assert.False(Default().IsExhausted(new InvalidOperationException(message)));
    }



    [Fact]
    public void IsExhausted_when_only_an_inner_exception_matches_is_true()
    {
        var failure = new InvalidOperationException
        (
            "The retry limit was exceeded.",
            new TimeoutException("outer", new InvalidOperationException("free limit reached"))
        );

        Assert.True(Default().IsExhausted(failure));
    }



    [Fact]
    public void Constructor_when_the_reader_of_error_numbers_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new FreeQuotaClassifier([], NoMessage, null!));
    }



    [Theory]
    [InlineData(42119)]
    [InlineData(7)]
    public void IsExhausted_when_an_error_has_one_of_the_numbers_is_true(int number)
    {
        var classifier = new FreeQuotaClassifier([42119, 7], NoMessage, NumbersOfNumbered);

        Assert.True(classifier.IsExhausted(new NumberedException(18456, number)));
    }



    [Fact]
    public void IsExhausted_when_only_an_inner_exception_has_one_of_the_numbers_is_true()
    {
        var classifier = new FreeQuotaClassifier([42119], NoMessage, NumbersOfNumbered);

        Assert.True(classifier.IsExhausted(new InvalidOperationException("wrapped", new NumberedException(42119))));
    }



    [Fact]
    public void IsExhausted_when_no_error_has_one_of_the_numbers_is_false()
    {
        var classifier = new FreeQuotaClassifier([42119], NoMessage, NumbersOfNumbered);

        Assert.False(classifier.IsExhausted(new NumberedException(42118, 42120)));
        Assert.False(classifier.IsExhausted(new InvalidOperationException("42119")));
    }



    [Theory]
    [InlineData("2026-11-28T10:15:00+00:00", "2026-12-01T00:00:00+00:00")]
    [InlineData("2026-11-01T00:00:00+00:00", "2026-12-01T00:00:00+00:00")]
    [InlineData("2026-12-31T23:59:59+00:00", "2027-01-01T00:00:00+00:00")]
    [InlineData("2026-11-30T20:00:00-05:00", "2027-01-01T00:00:00+00:00")]
    [InlineData("2026-12-01T01:00:00+02:00", "2026-12-01T00:00:00+00:00")]
    [InlineData("2028-01-31T12:00:00+00:00", "2028-02-01T00:00:00+00:00")]
    public void ResetsAtUtc_when_given_an_instant_is_midnight_UTC_on_the_first_day_of_the_next_month_in_UTC(string now, string expected)
    {
        var resets = FreeQuotaClassifier.ResetsAtUtc(DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), resets);
        Assert.Equal(TimeSpan.Zero, resets.Offset);
    }



    private static FreeQuotaClassifier Default()
    {
        return new FreeQuotaClassifier(FreeQuotaClassifier.DefaultErrorNumbers, FreeQuotaClassifier.DefaultMessagePattern, NoNumbers);
    }



    private static IEnumerable<int> NoNumbers(Exception exception)
    {
        return [];
    }



    private static IEnumerable<int> NumbersOfNumbered(Exception exception)
    {
        return exception is NumberedException numbered ? numbered.Numbers : [];
    }



    public sealed class NumberedException(params int[] numbers) : Exception("An error with numbers.")
    {
        public IReadOnlyList<int> Numbers { get; } = numbers;
    }
}
