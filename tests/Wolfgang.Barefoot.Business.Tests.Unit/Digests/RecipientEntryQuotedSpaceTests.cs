using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// An address with a space in it is refused even when the space is inside quotes, where the mail
/// library takes it as one address (DESIGN §8).
/// </summary>
public sealed class RecipientEntryQuotedSpaceTests
{
    [Theory]
    [InlineData("\"lee example\"@example.com")]
    [InlineData("\"lee\texample\"@example.com")]
    public void Of_when_a_quoted_local_part_holds_a_space_refuses_the_address(string address)
    {
        var refused = Assert.Throws<ErrorCodeException>
        (
            () => RecipientEntry.Of(Guid.Parse("40000000-0000-4000-8000-000000000002"), new RecipientRequest(address, "Lee"))
        );

        Assert.Same(RecipientErrors.AddressInvalid, refused.Code);
    }
}
