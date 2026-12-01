using Wolfgang.Barefoot.Business.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// A digest always goes to the owner's sign-in address, and to each extra recipient of the search
/// once (ADR 0006 §2; Barefoot#103).
/// </summary>
public sealed class DigestRecipientsTests
{
    private static readonly Guid Owner = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");



    [Fact]
    public void Of_when_the_search_has_no_extras_mails_the_owner_alone()
    {
        var addressees = DigestRecipients.Of(Owner, "  pat@example.com ", []);

        Assert.Equal([new DigestAddressee(Owner, "pat@example.com")], addressees);
    }



    [Fact]
    public void Of_when_the_search_has_extras_puts_the_owner_first_and_the_extras_in_address_order()
    {
        var addressees = DigestRecipients.Of(Owner, "pat@example.com", ["sam@example.com", " lee@example.com "]);

        Assert.Equal
        (
            [
                new DigestAddressee(Owner, "pat@example.com"),
                new DigestAddressee(UserId: null, "lee@example.com"),
                new DigestAddressee(UserId: null, "sam@example.com"),
            ],
            addressees
        );
    }



    [Fact]
    public void Of_when_an_extra_is_named_twice_or_differs_only_in_case_mails_it_once()
    {
        var addressees = DigestRecipients.Of(Owner, "pat@example.com", ["lee@example.com", "LEE@example.com", " lee@example.com"]);

        Assert.Equal(2, addressees.Count);
        Assert.Equal(Owner, addressees[0].UserId);
        Assert.Null(addressees[1].UserId);
        Assert.Equal("lee@example.com", addressees[1].Address);
    }



    [Fact]
    public void Of_when_an_extra_is_the_owners_own_address_does_not_mail_the_owner_twice()
    {
        var addressees = DigestRecipients.Of(Owner, "pat@example.com", ["PAT@example.com", "pat@example.com"]);

        Assert.Equal([new DigestAddressee(Owner, "pat@example.com")], addressees);
    }



    [Fact]
    public void Of_when_an_extra_is_empty_leaves_it_out()
    {
        var addressees = DigestRecipients.Of(Owner, "pat@example.com", ["", "  ", "lee@example.com"]);

        Assert.Equal(["pat@example.com", "lee@example.com"], addressees.Select(addressee => addressee.Address));
    }



    [Fact]
    public void Of_when_the_owner_has_no_address_or_the_extras_are_null_throws()
    {
        Assert.Throws<ArgumentException>("ownerAddress", () => DigestRecipients.Of(Owner, " ", []));
        Assert.Throws<ArgumentNullException>("ownerAddress", () => DigestRecipients.Of(Owner, null!, []));
        Assert.Throws<ArgumentNullException>("extraAddresses", () => DigestRecipients.Of(Owner, "pat@example.com", null!));
    }
}
