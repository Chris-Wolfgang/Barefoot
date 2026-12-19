using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Mail;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Mail;

/// <summary>The mail server options are checked when the API starts (Barefoot#111, Barefoot#137).</summary>
public sealed class SmtpOptionsValidatorTests
{
    [Fact]
    public void Validate_when_no_host_is_set_succeeds_whatever_else_is_set()
    {
        var result = Validator().Validate(null, new SmtpOptions { Port = 0, Username = "digests@example.com" });

        Assert.True(result.Succeeded);
    }



    [Theory]
    [InlineData(1, "StartTls", "digests@example.com", "secret")]
    [InlineData(65535, "SslOnConnect", "digests@example.com", "secret")]
    [InlineData(25, "None", null, null)]
    public void Validate_when_the_server_can_be_reached_succeeds(int port, string mode, string? username, string? password)
    {
        var options = new SmtpOptions { Host = "smtp.example.com", Port = port, TlsMode = Enum.Parse<SmtpTlsMode>(mode), Username = username, Password = password };

        var result = Validator().Validate(null, options);

        Assert.True(result.Succeeded);
    }



    [Theory]
    [InlineData("", 587, "StartTls", null, null, "Smtp:Host is blank.")]
    [InlineData("smtp.example.com", 0, "StartTls", null, null, "Smtp:Port is 0; a port is from 1 to 65535.")]
    [InlineData("smtp.example.com", 65536, "StartTls", null, null, "Smtp:Port is 65536; a port is from 1 to 65535.")]
    [InlineData("smtp.example.com", 587, "7", null, null, "Smtp:TlsMode is not StartTls, SslOnConnect or None.")]
    [InlineData("smtp.example.com", 587, "StartTls", "digests@example.com", null, "Smtp:Username and Smtp:Password are set together or not at all.")]
    [InlineData("smtp.example.com", 587, "StartTls", null, "secret", "Smtp:Username and Smtp:Password are set together or not at all.")]
    [InlineData("smtp.example.com", 25, "None", "digests@example.com", "secret", "Smtp:TlsMode is None, which would send the password in the clear; use StartTls or SslOnConnect.")]
    public void Validate_when_a_value_cannot_reach_the_server_names_its_key(string host, int port, string mode, string? username, string? password, string failure)
    {
        var options = new SmtpOptions { Host = host, Port = port, TlsMode = Enum.Parse<SmtpTlsMode>(mode), Username = username, Password = password };

        var result = Validator().Validate(null, options);

        Assert.Equal([failure], result.Failures);
    }



    [Fact]
    public void Validate_when_several_values_are_wrong_names_every_key()
    {
        var result = Validator().Validate(null, new SmtpOptions { Host = " ", Port = -1, Password = "secret" });

        Assert.Equal
        (
            [
                "Smtp:Host is blank.",
                "Smtp:Port is -1; a port is from 1 to 65535.",
                "Smtp:Username and Smtp:Password are set together or not at all.",
            ],
            result.Failures
        );
    }



    [Fact]
    public void Validate_when_a_host_is_set_but_no_sender_address_names_the_sender_key()
    {
        var validator = new SmtpOptionsValidator(Options.Create(new MailOptions()));

        var result = validator.Validate(null, new SmtpOptions { Host = "smtp.example.com" });

        Assert.Equal(["Mail:FromAddress is not set; a mail server takes no message without the address it is from."], result.Failures);
    }



    [Fact]
    public void Validate_when_no_host_is_set_needs_no_sender_address()
    {
        var validator = new SmtpOptionsValidator(Options.Create(new MailOptions()));

        Assert.True(validator.Validate(null, new SmtpOptions()).Succeeded);
    }



    [Fact]
    public void SmtpOptionsValidator_when_given_no_mail_options_throws()
    {
        Assert.Throws<ArgumentNullException>("mail", () => new SmtpOptionsValidator(null!));
    }



    [Fact]
    public async Task AddMail_when_the_host_starts_with_a_mail_server_and_no_sender_address_refuses_to_start_naming_the_key()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example", "--Smtp:Host=smtp.example.com"]);

        var refusal = Assert.Throws<OptionsValidationException>(() => app.Services.GetRequiredService<IOptions<SmtpOptions>>().Value);

        Assert.Equal(["Mail:FromAddress is not set; a mail server takes no message without the address it is from."], refusal.Failures);
    }



    [Fact]
    public void SmtpOptions_when_new_uses_the_submission_port_with_starttls()
    {
        var options = new SmtpOptions();

        Assert.Equal(587, options.Port);
        Assert.Equal(SmtpTlsMode.StartTls, options.TlsMode);
    }



    [Fact]
    public void Validate_when_given_no_options_throws()
    {
        Assert.Throws<ArgumentNullException>("options", () => Validator().Validate(null, null!));
    }



    [Fact]
    public async Task AddMail_when_the_host_starts_with_a_port_out_of_range_refuses_to_start_naming_the_key()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example", "--Smtp:Host=smtp.example.com", "--Smtp:Port=70000", "--Mail:FromAddress=digests@example.com"]);

        var refusal = Assert.Throws<OptionsValidationException>(() => app.Services.GetRequiredService<IOptions<SmtpOptions>>().Value);

        Assert.Equal(["Smtp:Port is 70000; a port is from 1 to 65535."], refusal.Failures);
    }



    private static SmtpOptionsValidator Validator()
    {
        return new SmtpOptionsValidator(Options.Create(new MailOptions { FromAddress = "digests@example.com" }));
    }
}
