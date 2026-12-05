using Wolfgang.Barefoot.Core.Concurrency;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Concurrency;

public sealed class EntityTagTests
{
    [Theory]
    [InlineData(0, "\"0\"")]
    [InlineData(7, "\"7\"")]
    [InlineData(long.MaxValue, "\"9223372036854775807\"")]
    public void Of_when_given_a_version_puts_it_in_quotes(long version, string tag)
    {
        Assert.Equal(tag, EntityTag.Of(version));
    }



    [Fact]
    public void Of_when_the_version_is_negative_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>("version", () => EntityTag.Of(-1));
    }



    [Theory]
    [InlineData("\"0\"", 0)]
    [InlineData("\"7\"", 7)]
    [InlineData("  \"12\" ", 12)]
    [InlineData("\"9223372036854775807\"", long.MaxValue)]
    public void TryParse_when_given_one_strong_tag_reads_its_version(string tag, long version)
    {
        Assert.True(EntityTag.TryParse(tag, out var read));
        Assert.Equal(version, read);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("7")]
    [InlineData("\"\"")]
    [InlineData("\"7")]
    [InlineData("7\"")]
    [InlineData("W/\"7\"")]
    [InlineData("\"7\", \"8\"")]
    [InlineData("\"-7\"")]
    [InlineData("\"+7\"")]
    [InlineData("\"7 \"")]
    [InlineData("\"seven\"")]
    [InlineData("\"９\"")]
    [InlineData("\"9223372036854775808\"")]
    public void TryParse_when_given_anything_else_reads_nothing(string? tag)
    {
        Assert.False(EntityTag.TryParse(tag, out var read));
        Assert.Equal(0, read);
    }



    [Fact]
    public void TryParse_when_given_what_Of_made_reads_the_same_version()
    {
        Assert.True(EntityTag.TryParse(EntityTag.Of(41), out var read));
        Assert.Equal(41, read);
    }
}
