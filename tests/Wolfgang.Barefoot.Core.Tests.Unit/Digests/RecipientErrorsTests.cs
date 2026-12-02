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
}
