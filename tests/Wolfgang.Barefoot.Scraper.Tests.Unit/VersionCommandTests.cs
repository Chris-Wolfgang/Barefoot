using System.Reflection;
using System.Reflection.Emit;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// <see cref="VersionCommand"/>: the build of the tool and the contract revision it was built for.
/// </summary>
public sealed class VersionCommandTests
{
    [Fact]
    public void Text_when_the_build_recorded_a_version_names_it_and_the_contract_revision()
    {
        var build = typeof(ScraperHost)
            .Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion;

        Assert.Equal
        (
            $"bf-scraper {build}{Environment.NewLine}contract v0 revision {ContractVersion.Revision}",
            VersionCommand.Text(typeof(ScraperHost).Assembly)
        );
    }



    [Fact]
    public void Text_when_the_build_recorded_no_version_names_the_assemblys_own()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly
        (
            new AssemblyName("NoBuildVersion") { Version = new Version(1, 2, 3, 4) },
            AssemblyBuilderAccess.Run
        );

        Assert.StartsWith($"bf-scraper 1.2.3.4{Environment.NewLine}", VersionCommand.Text(assembly), StringComparison.Ordinal);
    }
}
