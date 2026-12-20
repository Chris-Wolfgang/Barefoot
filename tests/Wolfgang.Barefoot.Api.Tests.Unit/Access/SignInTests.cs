using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Wolfgang.Barefoot.Api.Access;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Access;

/// <summary>
/// <c>Auth:Mode</c> is read once at start-up, and a value the API cannot honour stops it there with
/// the key named (docs/plans/api-foundation.md, decision A; Barefoot#137).
/// </summary>
public sealed class SignInTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("None")]
    public void ModeOf_when_the_mode_is_not_set_or_None_is_None(string? value)
    {
        Assert.Equal(SignInMode.None, SignIn.ModeOf(Configuration(value), Environment(Environments.Production)));
    }



    [Fact]
    public void ModeOf_when_Local_in_Development_is_Local()
    {
        Assert.Equal(SignInMode.Local, SignIn.ModeOf(Configuration("Local"), Environment(Environments.Development)));
    }



    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void ModeOf_when_Local_outside_Development_throws_naming_the_key_and_the_environment(string environment)
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => SignIn.ModeOf(Configuration("Local"), Environment(environment)));

        Assert.Equal
        (
            $"Auth:Mode is Local, which only a Development environment may use; this environment is {environment}.",
            thrown.Message
        );
    }



    [Theory]
    [InlineData("local")]
    [InlineData("entra")]
    [InlineData("1")]
    public void ModeOf_when_the_value_names_no_mode_throws_naming_the_key_and_the_value(string value)
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => SignIn.ModeOf(Configuration(value), Environment(Environments.Development)));

        Assert.Equal($"Auth:Mode is '{value}', which is not a sign-in mode. Use None, Local or Entra.", thrown.Message);
    }



    [Fact]
    public void ModeOf_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("configuration", () => SignIn.ModeOf(null!, Environment(Environments.Development)));
        Assert.Throws<ArgumentNullException>("environment", () => SignIn.ModeOf(Configuration(null), null!));
    }



    [Fact]
    public void AddSignIn_when_given_no_builder_throws()
    {
        Assert.Throws<ArgumentNullException>("builder", () => SignIn.AddSignIn(null!));
    }



    private static IConfiguration Configuration(string? mode)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>(SignIn.ModeKey, mode)])
            .Build();
    }



    private static HostingEnvironment Environment(string name)
    {
        return new HostingEnvironment { EnvironmentName = name };
    }
}
