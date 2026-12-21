using System.Net;
using Microsoft.Identity.Client;
using Microsoft.Identity.Web;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary><see cref="SignInNeeded"/>: which failures of a page signing in again mends.</summary>
public sealed class SignInNeededTests
{
    /// <summary>A failure, whether signing in mends it, whether it comes from the session itself, and whether it is a lost token.</summary>
    public static readonly TheoryData<Exception, bool, bool, bool> Failures = new()
    {
        { new SessionOverException(), true, true, false },
        { new MicrosoftIdentityWebChallengeUserException(new MsalUiRequiredException("user_null", "No account in the cache."), ["scope"]), true, true, true },
        { new ApiCallException(HttpStatusCode.Unauthorized, null), true, false, false },
        { new AggregateException(new SessionOverException()), true, true, false },
        { new AggregateException(new SessionOverException(), new InvalidOperationException("The page failed too.")), false, false, false },
        { new ApiCallException(HttpStatusCode.Forbidden, null), false, false, false },
        { new InvalidOperationException("The page failed."), false, false, false },
    };



    [Theory]
    [MemberData(nameof(Failures), DisableDiscoveryEnumeration = true)]
    public void After_when_a_page_failed_says_whether_signing_in_mends_it(Exception failure, bool needed, bool ofTheSession, bool lostToken)
    {
        Assert.Equal((needed, ofTheSession, lostToken), (SignInNeeded.After(failure), SignInNeeded.IsOfTheSession(failure), SignInNeeded.IsLostToken(failure)));
    }
}
