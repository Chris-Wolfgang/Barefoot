using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolfgang.Barefoot.Api.Mail;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>
/// The real API host sends a digest from the configured sender address under the name of the
/// setting <c>digest.sender_display_name</c> (Barefoot#111). The stores are in memory; the mail
/// client is the host's own pickup folder.
/// </summary>
public sealed class DigestSenderTests : IDisposable
{
    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly Guid Search = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "barefoot-sender-" + Guid.NewGuid().ToString("N"));

    private readonly InMemoryDeliveryStore _deliveries = new();

    private readonly InMemorySettings _settings = new();



    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }



    [Fact]
    public async Task SendPendingAsync_when_the_host_has_a_sender_address_writes_it_with_the_name_of_the_setting()
    {
        _settings.Set(DigestSettings.SenderDisplayName, "Resort watch");
        _deliveries.Hold
        (
            RunId,
            new PendingDelivery
            {
                Id = Guid.Parse("70000000-0000-4000-8000-000000000001"),
                SearchId = Search,
                Address = "lee@example.com",
                Subject = "Winter week",
                HtmlBody = "<p>Garden room</p>",
                TextBody = "Garden room",
            }
        );

        await using var factory = Factory();
        await using var scope = factory.Services.CreateAsyncScope();

        var answer = await scope.ServiceProvider
            .GetRequiredService<DigestSending>()
            .SendPendingAsync(RunId, CancellationToken.None);

        var file = Assert.Single(Directory.GetFiles(_folder));
        Assert.Equal(1, answer.SentCount);
        Assert.StartsWith
        (
            "From: =?utf-8?B?" + Convert.ToBase64String(Encoding.UTF8.GetBytes("Resort watch")) + "?= <digests@barefoot.example>\r\n",
            await File.ReadAllTextAsync(file, Encoding.ASCII),
            StringComparison.Ordinal
        );
    }



    private WebApplicationFactory<Program> Factory()
    {
        var searches = new InMemoryRunNoticeStore();
        searches.Hold(Search, new SearchOwner(Guid.NewGuid(), "Winter week"));

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder
            (
                builder =>
                {
                    builder.UseSetting(MailOptions.PickupFolderKey, _folder);
                    builder.UseSetting(MailOptions.FromAddressKey, "digests@barefoot.example");
                    builder.ConfigureTestServices
                    (
                        services =>
                        {
                            services.RemoveAll<IDeliveryStore>();
                            services.RemoveAll<IRunStore>();
                            services.RemoveAll<IRunNoticeStore>();
                            services.RemoveAll<IIssueStore>();
                            services.RemoveAll<ISettings>();
                            services.AddSingleton<IDeliveryStore>(_deliveries);
                            services.AddSingleton<IRunStore>(new InMemoryRunStore());
                            services.AddSingleton<IRunNoticeStore>(searches);
                            services.AddSingleton<IIssueStore>(new InMemoryIssueStore());
                            services.AddSingleton<ISettings>(_settings);
                        }
                    );
                }
            );
    }
}
