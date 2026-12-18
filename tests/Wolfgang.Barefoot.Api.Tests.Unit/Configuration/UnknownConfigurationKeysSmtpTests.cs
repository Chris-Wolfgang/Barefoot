using Microsoft.Extensions.Configuration;
using Wolfgang.Barefoot.Api.Configuration;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Configuration;

/// <summary>The mail server section is one the API checks for unknown keys (Barefoot#111).</summary>
public sealed class UnknownConfigurationKeysSmtpTests
{
    [Fact]
    public void Find_when_smtp_keys_are_known_or_not_reports_only_the_unknown_one()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection
            (
                new Dictionary<string, string?>
                {
                    ["Smtp:Host"] = "smtp.example.com",
                    ["smtp:port"] = "587",
                    ["Smtp:TlsMode"] = "StartTls",
                    ["Smtp:Username"] = "digests@example.com",
                    ["Smtp:Password"] = "secret",
                    ["Smtp:Hots"] = "smtp.example.com",
                }
            )
            .Build();

        Assert.Equal(["Smtp:Hots"], UnknownConfigurationKeys.Find(configuration));
    }
}
