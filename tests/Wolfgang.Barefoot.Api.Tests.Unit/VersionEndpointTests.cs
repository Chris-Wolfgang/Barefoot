using System.Reflection;
using System.Reflection.Emit;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

public sealed class VersionEndpointTests
{
    [Fact]
    public void Current_when_read_names_this_build_and_the_contract_it_serves()
    {
        Assert.Equal
        (
            new VersionResponse
            (
                VersionEndpoint.BuildVersionOf(typeof(VersionEndpoint).Assembly),
                ContractVersion.Name,
                ContractVersion.Revision
            ),
            VersionEndpoint.Current
        );
    }



    [Fact]
    public void BuildVersionOf_when_the_build_recorded_a_version_returns_it()
    {
        var assembly = typeof(VersionEndpoint).Assembly;

        Assert.Equal
        (
            assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion,
            VersionEndpoint.BuildVersionOf(assembly)
        );
    }



    [Fact]
    public void BuildVersionOf_when_the_build_recorded_none_returns_the_assembly_version()
    {
        var unstamped = AssemblyBuilder.DefineDynamicAssembly
        (
            new AssemblyName("Unstamped") { Version = new Version(4, 3, 2, 1) },
            AssemblyBuilderAccess.Run
        );

        Assert.Equal("4.3.2.1", VersionEndpoint.BuildVersionOf(unstamped));
    }
}
