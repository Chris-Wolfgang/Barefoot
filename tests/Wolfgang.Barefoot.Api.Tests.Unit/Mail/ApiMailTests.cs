using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Mail;
using Wolfgang.Barefoot.Core.Mail;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Mail;

/// <summary>The mail client as <see cref="ApiHost.Create"/> registers it (Barefoot#106).</summary>
public sealed class ApiMailTests
{
    [Fact]
    public async Task Create_when_a_pickup_folder_is_set_hands_mail_to_one_pickup_folder_client()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example", "--Mail:PickupFolder=C:/mail"]);

        var client = app.Services.GetRequiredService<ISmtpClient>();

        Assert.IsType<PickupFolderMailClient>(client);
        Assert.Same(client, app.Services.GetRequiredService<ISmtpClient>());
        Assert.Equal("C:/mail", app.Services.GetRequiredService<IOptions<MailOptions>>().Value.PickupFolder);
    }



    [Fact]
    public void AddMail_when_given_no_services_throws()
    {
        Assert.Throws<ArgumentNullException>("services", () => ApiMail.AddMail(null!));
    }
}
