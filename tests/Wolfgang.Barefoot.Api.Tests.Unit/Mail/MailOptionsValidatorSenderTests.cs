using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Mail;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Mail;

/// <summary>The sender address of <see cref="MailOptions"/>, checked at start-up (Barefoot#111).</summary>
public sealed class MailOptionsValidatorSenderTests
{
    private const string Refusal = "Mail:FromAddress is not one e-mail address with nothing else around it.";



    [Theory]
    [InlineData(null)]
    [InlineData("digests@barefoot.example")]
    public void Validate_when_the_sender_address_is_unset_or_one_address_succeeds(string? address)
    {
        var result = new MailOptionsValidator().Validate(null, new MailOptions { FromAddress = address });

        Assert.True(result.Succeeded);
    }



    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("digests")]
    [InlineData("Barefoot <digests@barefoot.example>")]
    [InlineData("digests@barefoot.example\r\nBcc: sam@example.com")]
    [InlineData(" digests@barefoot.example")]
    [InlineData("\"barefoot digests\"@barefoot.example")]
    public void Validate_when_the_sender_address_is_not_one_bare_address_names_its_key(string address)
    {
        var result = new MailOptionsValidator().Validate(null, new MailOptions { FromAddress = address });

        Assert.Equal([Refusal], result.Failures);
    }



    [Fact]
    public void Validate_when_the_folder_and_the_address_are_both_wrong_names_both_keys()
    {
        var result = new MailOptionsValidator().Validate(null, new MailOptions { PickupFolder = " ", FromAddress = "digests" });

        Assert.Equal(["Mail:PickupFolder is blank.", Refusal], result.Failures);
    }



    [Fact]
    public async Task AddMail_when_the_host_starts_with_a_sender_address_binds_it()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example", "--Mail:FromAddress=digests@barefoot.example"]);

        Assert.Equal("digests@barefoot.example", app.Services.GetRequiredService<IOptions<MailOptions>>().Value.FromAddress);
    }



    [Fact]
    public async Task AddMail_when_the_host_starts_with_a_sender_that_is_no_address_refuses_to_start_naming_the_key()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example", "--Mail:FromAddress=digests"]);

        var refusal = Assert.Throws<OptionsValidationException>(() => app.Services.GetRequiredService<IOptions<MailOptions>>().Value);

        Assert.Equal([Refusal], refusal.Failures);
    }
}
