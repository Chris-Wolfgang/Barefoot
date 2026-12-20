using Wolfgang.Barefoot.Web.ApiAccess;

namespace Wolfgang.Barefoot.Web.Tests.Unit.ApiAccess;

/// <summary>
/// <see cref="ApiOptions"/>: the address the client sends to, ending in a slash.
/// </summary>
public sealed class ApiOptionsTests
{
    [Theory]
    [InlineData("https://api.example.com/", "https://api.example.com/")]
    [InlineData("https://api.example.com/barefoot", "https://api.example.com/barefoot/")]
    [InlineData("https://api.example.com/barefoot/", "https://api.example.com/barefoot/")]
    public void BaseAddress_when_the_address_is_set_ends_it_in_a_slash(string address, string expected)
    {
        var options = new ApiOptions { BaseUrl = new Uri(address) };

        Assert.Equal(new Uri(expected), options.BaseAddress());
    }



    [Fact]
    public void BaseAddress_when_the_address_is_not_set_throws_naming_the_key()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => new ApiOptions().BaseAddress());

        Assert.Equal("Api:BaseUrl is not set.", exception.Message);
    }
}
