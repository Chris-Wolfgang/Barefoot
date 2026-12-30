using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Tests.Unit;

/// <summary>
/// The web host run in memory, signed in by nobody unless a test names a mode (Barefoot#937).
/// </summary>
/// <remarks>
/// <see cref="WebApplicationFactory{TEntryPoint}"/> runs the host in Development, which loads the user secrets
/// of <c>Wolfgang.Barefoot.Web</c>. A <see cref="WebSignIn.ModeKey"/> a developer keeps there to run the site
/// would otherwise reach every test that expects no sign-in, and fail it on that machine only. A host setting
/// wins over user secrets, and a test's own <c>UseSetting</c> of the key, applied after this one, wins over it.
/// </remarks>
internal sealed class WebTestHost : WebApplicationFactory<Program>
{
    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseSetting(WebSignIn.ModeKey, nameof(WebSignInMode.None));
    }
}
