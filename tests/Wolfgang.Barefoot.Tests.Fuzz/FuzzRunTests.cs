namespace Wolfgang.Barefoot.Tests.Fuzz;

/// <summary>
/// How many inputs a property is tried with.
/// </summary>
public sealed class FuzzRunTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("many")]
    [InlineData("0")]
    [InlineData("-5")]
    public void IterationsOf_when_the_text_is_not_a_positive_whole_number_gives_the_default(string? text)
    {
        Assert.Equal(1000, FuzzRun.IterationsOf(text));
    }



    [Fact]
    public void IterationsOf_when_the_text_is_a_positive_whole_number_gives_it()
    {
        Assert.Equal(250000, FuzzRun.IterationsOf("250000"));
    }



    [Fact]
    public void Iterations_when_read_is_positive()
    {
        Assert.True(FuzzRun.Iterations > 0);
    }
}
