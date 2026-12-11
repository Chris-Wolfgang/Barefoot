using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Api.Configuration;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Configuration;

/// <summary>An unknown key under the API's own sections is reported at start-up (docs/SETTINGS.md).</summary>
public sealed class UnknownConfigurationKeysTests
{
    [Fact]
    public void Find_when_every_key_is_an_option_whatever_its_case_reports_nothing()
    {
        var configuration = Configuration
        (
            ("Barefoot:WebUiBaseUrl", "https://app.example.com"),
            ("barefoot:productname", "Barefoot"),
            ("Database:ConnectTimeoutSeconds", "30"),
            ("Database:FreeQuotaErrorNumbers:0", "40613"),
            ("Mail:PickupFolder", "pickup"),
            ("Logging:LogLevel:Default", "Warning"),
            ("Something:Else", "not one of the API's sections")
        );

        Assert.Empty(UnknownConfigurationKeys.Find(configuration));
    }



    [Fact]
    public void Find_when_keys_are_unknown_reports_each_by_its_full_path_in_section_order()
    {
        var configuration = Configuration
        (
            ("Mail:Pickup", "pickup"),
            ("Barefoot:WebUiBaseUri", "https://app.example.com"),
            ("Database:Retries", "3"),
            ("Barefoot:Digest:Tagline", "nested")
        );

        Assert.Equal
        (
            ["Barefoot:Digest", "Barefoot:WebUiBaseUri", "Database:Retries", "Mail:Pickup"],
            UnknownConfigurationKeys.Find(configuration)
        );
    }



    [Fact]
    public void Warn_when_a_key_is_unknown_logs_one_warning_naming_it()
    {
        var log = new RecordingLogger();

        UnknownConfigurationKeys.Warn(Configuration(("Mail:Pickup", "pickup")), log);

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("Configuration key Mail:Pickup is not known, so it is ignored. Check its spelling and its section.", entry.Message);
    }



    [Fact]
    public void Warn_when_every_key_is_known_logs_nothing()
    {
        var log = new RecordingLogger();

        UnknownConfigurationKeys.Warn(Configuration(("Mail:PickupFolder", "pickup")), log);

        Assert.Empty(log.Entries);
    }



    [Fact]
    public void Find_when_given_no_configuration_throws_and_so_does_Warn_given_no_log()
    {
        Assert.Throws<ArgumentNullException>("configuration", () => UnknownConfigurationKeys.Find(null!));
        Assert.Throws<ArgumentNullException>("log", () => UnknownConfigurationKeys.Warn(Configuration(), null!));
    }



    private static IConfiguration Configuration(params (string Key, string Value)[] values)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value)))
            .Build();
    }
}
