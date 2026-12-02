using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

public sealed class RecipientEntryTests
{
    private static readonly Guid Owner = Guid.Parse("40000000-0000-4000-8000-000000000002");



    [Fact]
    public void Of_when_the_entry_is_good_gives_it_trimmed_with_the_address_in_lower_case()
    {
        var entry = RecipientEntry.Of(Owner, new RecipientRequest("  Lee.Example@Example.COM ", "  Lee Example "));

        Assert.Equal(new NewRecipient(Owner, "lee.example@example.com", "Lee Example"), entry);
    }



    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Of_when_the_address_is_empty_refuses_it(string? address)
    {
        var refused = Assert.Throws<ErrorCodeException>(() => RecipientEntry.Of(Owner, new RecipientRequest(address!, "Lee Example")));

        Assert.Same(RecipientErrors.AddressRequired, refused.Code);
    }



    [Theory]
    [InlineData("lee")]
    [InlineData("lee@")]
    [InlineData("@example.com")]
    [InlineData("lee@example")]
    [InlineData("lee@.com")]
    [InlineData("lee@example.")]
    [InlineData("lee example@example.com")]
    [InlineData("Lee <lee@example.com>")]
    [InlineData("lee@example.com, sam@example.com")]
    public void Of_when_the_address_is_not_one_bare_address_refuses_it(string address)
    {
        var refused = Assert.Throws<ErrorCodeException>(() => RecipientEntry.Of(Owner, new RecipientRequest(address, "Lee Example")));

        Assert.Same(RecipientErrors.AddressInvalid, refused.Code);
        Assert.Contains(address, refused.Message, StringComparison.Ordinal);
    }



    [Fact]
    public void Of_when_the_address_is_at_or_over_the_stored_length_keeps_or_refuses_it()
    {
        var labels = string.Concat(Enumerable.Repeat(new string('b', 63) + ".", 3));
        var longest = new string('a', 64) + "@" + labels + new string('b', 59) + ".com";
        var tooLong = "a" + longest;

        var refused = Assert.Throws<ErrorCodeException>(() => RecipientEntry.Of(Owner, new RecipientRequest(tooLong, "Lee Example")));

        Assert.Equal(320, longest.Length);
        Assert.Equal(longest, RecipientEntry.Of(Owner, new RecipientRequest(longest, "Lee Example")).Address);
        Assert.Same(RecipientErrors.AddressTooLong, refused.Code);
    }



    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Of_when_the_name_is_empty_refuses_it(string? name)
    {
        var refused = Assert.Throws<ErrorCodeException>(() => RecipientEntry.Of(Owner, new RecipientRequest("lee@example.com", name!)));

        Assert.Same(RecipientErrors.NameRequired, refused.Code);
    }



    [Fact]
    public void Of_when_the_name_is_at_or_over_the_stored_length_keeps_or_refuses_it()
    {
        var longest = new string('n', 200);

        var refused = Assert.Throws<ErrorCodeException>(() => RecipientEntry.Of(Owner, new RecipientRequest("lee@example.com", longest + "n")));

        Assert.Equal(longest, RecipientEntry.Of(Owner, new RecipientRequest("lee@example.com", longest)).DisplayName);
        Assert.Same(RecipientErrors.NameTooLong, refused.Code);
    }



    [Fact]
    public void Of_when_the_request_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("request", () => RecipientEntry.Of(Owner, null!));
    }
}
