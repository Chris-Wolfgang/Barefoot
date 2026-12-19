using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Data;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Data;

/// <summary>
/// No SQL password anywhere (ADR 0001, Barefoot#138): the API refuses a connection string that
/// carries one, naming the key and never the value.
/// </summary>
public sealed class DatabaseOptionsValidatorPasswordTests
{
    private const string Refusal = "ConnectionStrings:Barefoot carries a password; connect with a managed identity (Authentication=Active Directory Default) instead.";



    [Theory]
    [InlineData("Server=db.example;Database=Barefoot;User Id=app;Password=hunter2-secret")]
    [InlineData("Server=db.example;User Id=app;password=hunter2-secret")]
    [InlineData("Server=db.example;User Id=app;PASSWORD=hunter2-secret")]
    [InlineData("Server=db.example;UID=app;PWD=hunter2-secret")]
    [InlineData("Server=db.example;UID=app;pwd=hunter2-secret")]
    public void Validate_when_the_connection_string_carries_a_password_names_its_key_and_not_the_value(string connection)
    {
        var result = new DatabaseOptionsValidator().Validate(null, new DatabaseOptions { ConnectionString = connection });

        Assert.Equal([Refusal], result.Failures);
        Assert.DoesNotContain("hunter2", result.FailureMessage, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData("Server=db.example;Database=Barefoot;Authentication=Active Directory Default")]
    [InlineData("Server=db.example;Application Name='Password=hunter2-secret'")]
    [InlineData("Server=db.example;Application Name=\"PWD=hunter2-secret\"")]
    public void Validate_when_the_connection_string_has_no_password_keyword_succeeds(string connection)
    {
        var result = new DatabaseOptionsValidator().Validate(null, new DatabaseOptions { ConnectionString = connection });

        Assert.True(result.Succeeded);
    }



    [Fact]
    public async Task Create_when_the_connection_string_carries_a_password_refuses_to_start()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example;UID=app;PWD=hunter2-secret"]);

        var thrown = Assert.Throws<OptionsValidationException>(() => app.Services.GetRequiredService<IStartupValidator>().Validate());

        Assert.Equal([Refusal], thrown.Failures);
        Assert.DoesNotContain("hunter2", thrown.Message, StringComparison.Ordinal);
    }
}
