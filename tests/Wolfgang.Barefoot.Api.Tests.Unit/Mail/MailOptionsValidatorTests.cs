using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Mail;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Mail;

public sealed class MailOptionsValidatorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("mail")]
    [InlineData("/var/barefoot/mail")]
    public void Validate_when_the_pickup_folder_is_unset_or_a_path_succeeds(string? folder)
    {
        var result = new MailOptionsValidator().Validate(null, new MailOptions { PickupFolder = folder });

        Assert.True(result.Succeeded);
    }



    [Theory]
    [InlineData("", "Mail:PickupFolder is blank.")]
    [InlineData("   ", "Mail:PickupFolder is blank.")]
    [InlineData("mail\0box", "Mail:PickupFolder holds a character no path may hold.")]
    [InlineData("\0mail", "Mail:PickupFolder holds a character no path may hold.")]
    public void Validate_when_the_pickup_folder_cannot_be_a_folder_names_its_key(string folder, string failure)
    {
        var result = new MailOptionsValidator().Validate(null, new MailOptions { PickupFolder = folder });

        Assert.Equal([failure], result.Failures);
    }



    [Fact]
    public void Validate_when_given_no_options_throws()
    {
        Assert.Throws<ArgumentNullException>("options", () => new MailOptionsValidator().Validate(null, null!));
    }



    [Fact]
    public async Task AddMail_when_the_host_starts_with_a_blank_pickup_folder_refuses_to_start_naming_the_key()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example", "--Mail:PickupFolder= "]);

        var refusal = Assert.Throws<OptionsValidationException>(() => app.Services.GetRequiredService<IOptions<MailOptions>>().Value);

        Assert.Equal(["Mail:PickupFolder is blank."], refusal.Failures);
    }
}
