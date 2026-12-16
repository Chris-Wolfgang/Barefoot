using Microsoft.Extensions.Configuration;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Maintenance.Tests.Unit;

/// <summary>
/// With no error numbers in the configuration, the free-allowance check uses the default ones
/// (docs/MIGRATE.md, A sleeping or exhausted database).
/// </summary>
public sealed class FreeQuotaDefaultsTests
{
    [Fact]
    public void Read_when_no_error_numbers_are_configured_recognises_the_default_numbers()
    {
        var configuration = new ConfigurationBuilder().Build();

        var classifier = FreeQuota.Read(configuration, _ => FreeQuotaClassifier.DefaultErrorNumbers);

        Assert.NotNull(classifier);
        Assert.True(classifier.IsExhausted(new InvalidOperationException("A failure whose message names no allowance.")));
    }
}
