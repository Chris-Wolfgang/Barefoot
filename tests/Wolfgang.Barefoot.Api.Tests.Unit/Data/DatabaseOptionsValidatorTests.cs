using Wolfgang.Barefoot.Api.Data;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Data;

public sealed class DatabaseOptionsValidatorTests
{
    private const string Connection = "Server=db.example;Database=Barefoot";



    [Fact]
    public void Validate_when_the_options_can_connect_succeeds()
    {
        var result = new DatabaseOptionsValidator().Validate(null, new DatabaseOptions { ConnectionString = Connection, MaxRetryCount = 0 });

        Assert.True(result.Succeeded);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_when_the_connection_string_is_blank_names_its_key(string? connection)
    {
        var result = new DatabaseOptionsValidator().Validate(null, new DatabaseOptions { ConnectionString = connection });

        Assert.Equal(["ConnectionStrings:Barefoot is not set."], result.Failures);
    }



    [Theory]
    [InlineData("not a connection string")]
    [InlineData("Server=db.example;Connect Timeout=soon")]
    public void Validate_when_the_connection_string_cannot_be_read_names_its_key(string connection)
    {
        var result = new DatabaseOptionsValidator().Validate(null, new DatabaseOptions { ConnectionString = connection });

        Assert.Equal(["ConnectionStrings:Barefoot is not a SQL Server connection string."], result.Failures);
    }



    [Fact]
    public void Validate_when_a_time_is_not_positive_names_each_key()
    {
        var options = new DatabaseOptions
        {
            ConnectionString = Connection,
            ConnectTimeoutSeconds = 0,
            CommandTimeoutSeconds = -1,
            MaxRetryDelaySeconds = 0,
            MaxRetryCount = -1,
        };

        var result = new DatabaseOptionsValidator().Validate(null, options);

        Assert.Equal
        (
            [
                "Database:ConnectTimeoutSeconds is 0; it must be more than 0.",
                "Database:CommandTimeoutSeconds is -1; it must be more than 0.",
                "Database:MaxRetryDelaySeconds is 0; it must be more than 0.",
                "Database:MaxRetryCount is -1; it cannot be negative.",
            ],
            result.Failures
        );
    }



    [Theory]
    [InlineData("")]
    [InlineData("(?<=used) up")]
    public void Validate_when_the_quota_pattern_cannot_be_used_names_its_key(string pattern)
    {
        var result = new DatabaseOptionsValidator().Validate(null, new DatabaseOptions { ConnectionString = Connection, FreeQuotaMessagePattern = pattern });

        Assert.Equal(["Database:FreeQuotaMessagePattern is not a pattern the quota check can use."], result.Failures);
    }



    [Fact]
    public void Validate_when_given_no_options_throws()
    {
        Assert.Throws<ArgumentNullException>("options", () => new DatabaseOptionsValidator().Validate(null, null!));
    }
}
