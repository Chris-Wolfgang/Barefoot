using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Hardening;

/// <summary>
/// <see cref="SessionLifetimeOptionsValidator"/>: a session lifetime is refused at start-up, by key,
/// when it is below one unit or the idle lifetime outlasts the absolute one.
/// </summary>
public sealed class SessionLifetimeOptionsValidatorTests
{
    private readonly SessionLifetimeOptionsValidator _validator = new();



    [Fact]
    public void Validate_when_the_lifetimes_are_the_defaults_succeeds()
    {
        var options = new SessionLifetimeOptions();

        var result = _validator.Validate(Options.DefaultName, options);

        Assert.True(result.Succeeded);
        Assert.Equal(TimeSpan.FromHours(8), options.Absolute);
        Assert.Equal(TimeSpan.FromMinutes(30), options.Idle);
    }



    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 60)]
    public void Validate_when_each_lifetime_is_at_least_one_and_idle_is_within_absolute_succeeds(int absoluteHours, int idleMinutes)
    {
        var result = _validator.Validate(Options.DefaultName, new SessionLifetimeOptions { AbsoluteHours = absoluteHours, IdleMinutes = idleMinutes });

        Assert.True(result.Succeeded);
    }



    [Fact]
    public void Validate_when_the_absolute_lifetime_is_below_one_fails_naming_the_key()
    {
        var result = _validator.Validate(Options.DefaultName, new SessionLifetimeOptions { AbsoluteHours = 0, IdleMinutes = 30 });

        Assert.True(result.Failed);
        Assert.Equal
        (
            "Session:AbsoluteHours is 0; it must be at least 1.; Session:IdleMinutes is 30, longer than Session:AbsoluteHours (0 hours).",
            result.FailureMessage
        );
    }



    [Fact]
    public void Validate_when_the_idle_lifetime_is_below_one_fails_naming_the_key()
    {
        var result = _validator.Validate(Options.DefaultName, new SessionLifetimeOptions { IdleMinutes = 0 });

        Assert.True(result.Failed);
        Assert.Equal("Session:IdleMinutes is 0; it must be at least 1.", result.FailureMessage);
    }



    [Fact]
    public void Validate_when_the_idle_lifetime_outlasts_the_absolute_one_fails_naming_both_keys()
    {
        var result = _validator.Validate(Options.DefaultName, new SessionLifetimeOptions { AbsoluteHours = 1, IdleMinutes = 61 });

        Assert.True(result.Failed);
        Assert.Equal("Session:IdleMinutes is 61, longer than Session:AbsoluteHours (1 hours).", result.FailureMessage);
    }



    [Fact]
    public void Validate_when_the_options_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => _validator.Validate(Options.DefaultName, null!));
    }
}
