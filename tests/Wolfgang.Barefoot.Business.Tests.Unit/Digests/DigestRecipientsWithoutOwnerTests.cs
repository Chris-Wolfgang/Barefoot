using Wolfgang.Barefoot.Business.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// A digest of a search whose owner has no sign-in address goes to the extras alone (Barefoot#889).
/// </summary>
public sealed class DigestRecipientsWithoutOwnerTests
{
    [Fact]
    public void WithoutOwner_when_given_extras_answers_each_once_trimmed_and_in_order()
    {
        var addressees = DigestRecipients.WithoutOwner([" sam@example.com ", "", "  ", "ann@example.com", "SAM@example.com"]);

        Assert.Equal
        (
            [new DigestAddressee(UserId: null, "ann@example.com"), new DigestAddressee(UserId: null, "sam@example.com")],
            addressees
        );
    }



    [Fact]
    public void WithoutOwner_when_there_are_no_extras_answers_nobody()
    {
        Assert.Empty(DigestRecipients.WithoutOwner([]));
    }



    [Fact]
    public void WithoutOwner_when_the_extras_are_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("extraAddresses", () => DigestRecipients.WithoutOwner(null!));
    }
}
