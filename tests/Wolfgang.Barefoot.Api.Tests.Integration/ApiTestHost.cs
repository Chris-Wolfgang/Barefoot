using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Wolfgang.Barefoot.Api.Access;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>
/// The API run in memory, signed in by nobody unless a test names a mode (Barefoot#937).
/// </summary>
/// <remarks>
/// <see cref="WebApplicationFactory{TEntryPoint}"/> runs the host in Development, which loads the user secrets
/// of <c>Wolfgang.Barefoot.Api</c>. A <see cref="SignIn.ModeKey"/> a developer keeps there to run the API
/// would otherwise reach every test that expects no sign-in, and fail it on that machine only. A host setting
/// wins over user secrets, and a test's own <c>UseSetting</c> of the key, applied after this one, wins over it.
/// </remarks>
internal sealed class ApiTestHost : WebApplicationFactory<Program>
{
    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseSetting(SignIn.ModeKey, nameof(SignInMode.None));
    }
}
