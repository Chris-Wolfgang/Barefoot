using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Digests;

public sealed class RecipientErrorsTests
{
    [Fact]
    public void AddressRequired_when_read_is_a_422_warning()
    {
        Assert.Equal("recipient.address_required", RecipientErrors.AddressRequired.Name);
        Assert.Equal(422, RecipientErrors.AddressRequired.Status);
        Assert.Equal(ErrorSeverity.Warning, RecipientErrors.AddressRequired.Severity);
        Assert.Equal("Give the recipient an e-mail address.", RecipientErrors.AddressRequired.Format());
    }



    [Fact]
    public void AddressInvalid_when_formatted_quotes_what_was_given()
    {
        Assert.Equal("recipient.address_invalid", RecipientErrors.AddressInvalid.Name);
        Assert.Equal(422, RecipientErrors.AddressInvalid.Status);
        Assert.Equal("'lee' is not an e-mail address.", RecipientErrors.AddressInvalid.Format("lee"));
    }



    [Fact]
    public void AddressTooLong_when_formatted_says_the_most_characters()
    {
        Assert.Equal("recipient.address_too_long", RecipientErrors.AddressTooLong.Name);
        Assert.Equal(422, RecipientErrors.AddressTooLong.Status);
        Assert.Equal("An e-mail address is at most 320 characters.", RecipientErrors.AddressTooLong.Format(320));
    }



    [Fact]
    public void NameRequired_when_read_is_a_422_warning()
    {
        Assert.Equal("recipient.name_required", RecipientErrors.NameRequired.Name);
        Assert.Equal(422, RecipientErrors.NameRequired.Status);
        Assert.Equal("Give the recipient a name.", RecipientErrors.NameRequired.Format());
    }



    [Fact]
    public void NameTooLong_when_formatted_says_the_most_characters()
    {
        Assert.Equal("recipient.name_too_long", RecipientErrors.NameTooLong.Name);
        Assert.Equal(422, RecipientErrors.NameTooLong.Status);
        Assert.Equal("A name is at most 200 characters.", RecipientErrors.NameTooLong.Format(200));
    }



    [Fact]
    public void AddressTaken_when_formatted_is_the_409_of_ADR_0006_and_names_the_address()
    {
        Assert.Equal("recipient.address_taken", RecipientErrors.AddressTaken.Name);
        Assert.Equal(409, RecipientErrors.AddressTaken.Status);
        Assert.Equal("You already have a recipient with the address lee@example.com.", RecipientErrors.AddressTaken.Format("lee@example.com"));
    }



    [Fact]
    public void LimitReached_when_formatted_is_the_422_of_ADR_0006_and_says_the_limit()
    {
        Assert.Equal("recipient.limit_reached", RecipientErrors.LimitReached.Name);
        Assert.Equal(422, RecipientErrors.LimitReached.Status);
        Assert.Equal("An address book holds at most 5 recipients.", RecipientErrors.LimitReached.Format(5));
    }



    [Fact]
    public void OwnAddress_when_formatted_is_the_422_of_ADR_0006_and_says_where_digests_go()
    {
        Assert.Equal("recipient.own_address", RecipientErrors.OwnAddress.Name);
        Assert.Equal(422, RecipientErrors.OwnAddress.Status);
        Assert.Equal(ErrorSeverity.Warning, RecipientErrors.OwnAddress.Severity);
        Assert.Equal("That is the address you sign in with. Your digests already go to it.", RecipientErrors.OwnAddress.Format());
    }
}
