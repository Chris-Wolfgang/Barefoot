using System.Globalization;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Paging;

public sealed class KeysetSliceNegativeAmountTests
{
    public static TheoryData<decimal, decimal> OrderedPairs => new()
    {
        { -50m, -12.5m },
        { -1000m, -999.5m },
        { -0.0001m, 0m },
        { -0.0001m, -0.00001m },
        { -12.5m, 3m },
        { -1m, -0.9999m },
        { -9999999999999999.9999m, -0.0001m },
        { -0.9m, -0.1m },
    };



    [Theory]
    [MemberData(nameof(OrderedPairs))]
    public void Amount_when_the_smaller_is_negative_sorts_it_first_as_text(decimal smaller, decimal larger)
    {
        Assert.True
        (
            string.CompareOrdinal(KeysetSlice.Amount(smaller), KeysetSlice.Amount(larger)) < 0,
            $"{KeysetSlice.Amount(smaller)} should sort before {KeysetSlice.Amount(larger)}"
        );
    }



    [Fact]
    public void Amount_when_negative_keeps_the_width_of_an_amount_that_is_not()
    {
        Assert.Equal
        (
            "-9999999999999949.9999",
            KeysetSlice.Amount(-50m)
        );
    }



    [Theory]
    [InlineData("-0.00001", "0")]
    [InlineData("-0.00005", "-0.0001")]
    [InlineData("-0.00004", "-0")]
    public void Amount_when_amounts_round_to_the_same_four_decimals_gives_one_value(string first, string second)
    {
        Assert.Equal
        (
            KeysetSlice.Amount(decimal.Parse(second, CultureInfo.InvariantCulture)),
            KeysetSlice.Amount(decimal.Parse(first, CultureInfo.InvariantCulture))
        );
    }



    [Fact]
    public void Amount_when_zero_keeps_its_text()
    {
        Assert.Equal
        (
            "0000000000000000.0000",
            KeysetSlice.Amount(0m)
        );
    }



    [Fact]
    public void Amount_when_not_negative_keeps_its_text()
    {
        Assert.Equal
        (
            "0000000000000012.5000",
            KeysetSlice.Amount(12.5m)
        );
    }



    [Fact]
    public void Of_when_fares_are_negative_lists_the_cheapest_first_across_pages()
    {
        Row[] rows =
        [
            new(-12.5m, Id(1)),
            new(-50m, Id(2)),
            new(3m, Id(3)),
            new(-0.5m, Id(4)),
        ];
        var sort = new PageSort("fare", IsDescending: false);

        var first = KeysetSlice.Of(rows, new PageQuery(sort, Size: 2, Cursor: null), KeyOf);
        var second = KeysetSlice.Of(rows, new PageQuery(sort, Size: 2, Read(first.NextCursor)), KeyOf);

        Assert.Equal
        (
            [-50m, -12.5m, -0.5m, 3m],
            first.Items.Concat(second.Items).Select(row => row.Amount)
        );
    }



    private static (string SortValue, Guid RowId) KeyOf(Row row)
    {
        return (KeysetSlice.Amount(row.Amount), row.RowId);
    }



    private static PageCursor Read(string? text)
    {
        Assert.True(PageCursor.TryDecode(text, out var cursor));

        return cursor;
    }



    private static Guid Id(int n)
    {
        return new Guid(n, 0, 0, new byte[8]);
    }



    private sealed record Row(decimal Amount, Guid RowId);
}
