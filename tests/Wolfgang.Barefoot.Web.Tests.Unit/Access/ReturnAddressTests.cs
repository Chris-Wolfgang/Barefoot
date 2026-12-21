using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// <see cref="ReturnAddress"/>: only an address of this site is somewhere to land after signing in.
/// </summary>
public sealed class ReturnAddressTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/searches")]
    [InlineData("/results/7?airport=PHL&page=2")]
    public void LocalOrHome_when_the_address_is_of_this_site_keeps_it(string address)
    {
        Assert.Equal(address, ReturnAddress.LocalOrHome(address));
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("searches")]
    [InlineData("~/searches")]
    [InlineData("//example.com")]
    [InlineData("/\\example.com")]
    [InlineData("\\\\example.com")]
    [InlineData("/\t/example.com")]
    [InlineData("/searches\r\nSet-Cookie: a=b")]
    [InlineData(" /searches")]
    [InlineData("https://example.com/searches")]
    [InlineData("https:example.com")]
    [InlineData("javascript:alert(1)")]
    public void LocalOrHome_when_the_address_is_anything_else_answers_the_home_page(string? address)
    {
        Assert.Equal("/", ReturnAddress.LocalOrHome(address));
    }
}
