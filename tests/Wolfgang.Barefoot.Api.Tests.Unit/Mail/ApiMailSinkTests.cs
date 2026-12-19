using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Mail;
using Wolfgang.Barefoot.Core.Mail;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Mail;

/// <summary>The configuration chooses where mail goes: a mail server, or the pickup folder (Barefoot#111).</summary>
public sealed class ApiMailSinkTests
{
    [Fact]
    public async Task Create_when_a_mail_server_is_set_hands_mail_to_one_smtp_client_with_its_settings()
    {
        await using var app = ApiHost.Create
        (
            [
                "--environment=Production",
                "--ConnectionStrings:Barefoot=Server=db.example",
                "--Mail:PickupFolder=C:/mail",
                "--Mail:FromAddress=digests@example.com",
                "--Smtp:Host=smtp.example.com",
                "--Smtp:Port=465",
                "--Smtp:TlsMode=SslOnConnect",
                "--Smtp:Username=digests@example.com",
                "--Smtp:Password=secret",
            ]
        );

        var client = app.Services.GetRequiredService<ISmtpClient>();
        var options = app.Services.GetRequiredService<IOptions<SmtpOptions>>().Value;

        Assert.IsType<SmtpMailClient>(client);
        Assert.Same(client, app.Services.GetRequiredService<ISmtpClient>());
        Assert.Equal("smtp.example.com", options.Host);
        Assert.Equal(465, options.Port);
        Assert.Equal(SmtpTlsMode.SslOnConnect, options.TlsMode);
        Assert.Equal("digests@example.com", options.Username);
        Assert.Equal("secret", options.Password);
    }



    [Fact]
    public async Task Create_when_no_mail_server_is_set_hands_mail_to_the_pickup_folder()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        Assert.IsType<PickupFolderMailClient>(app.Services.GetRequiredService<ISmtpClient>());
    }
}
