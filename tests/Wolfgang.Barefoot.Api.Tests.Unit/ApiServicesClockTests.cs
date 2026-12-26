using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// The clock the composition root registers itself, not one left behind by the sign-in
/// (Barefoot#888). The builders here never call <c>AddSignIn</c>, and no connection is opened.
/// </summary>
public sealed class ApiServicesClockTests
{
    [Fact]
    public async Task AddBarefoot_when_nothing_else_registers_a_clock_registers_the_system_clock()
    {
        var builder = WebApplication.CreateBuilder(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        builder.AddBarefoot();

        await using var app = builder.Build();

        // TimeProvider.System is banned outside a composition root, so the test names its type.
        Assert.Equal
        (
            "SystemTimeProvider",
            app.Services.GetRequiredService<TimeProvider>().GetType().Name
        );
    }



    [Fact]
    public async Task AddBarefoot_when_a_clock_is_already_registered_keeps_that_clock()
    {
        var clock = TestClock.Create();
        var builder = WebApplication.CreateBuilder(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);
        builder.Services.AddSingleton<TimeProvider>(clock);

        builder.AddBarefoot();

        await using var app = builder.Build();

        Assert.Same
        (
            clock,
            app.Services.GetRequiredService<TimeProvider>()
        );
    }
}
