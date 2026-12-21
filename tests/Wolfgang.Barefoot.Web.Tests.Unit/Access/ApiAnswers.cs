using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>What the API answers <c>POST /users/me/sign-in</c> with.</summary>
internal static class ApiAnswers
{
    /// <summary>The person's row: the sign-in is recorded.</summary>
    internal static HttpResponseMessage Recorded()
    {
        var user = new UserResponse
        (
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            "Ada Lovelace",
            "ada@example.com",
            UserRole.Editor,
            ActiveSearchCount: 0,
            ActiveSearchLimit: 5,
            TestClock.DefaultStart,
            DisclaimerVersionAccepted: null,
            DisclaimerAcceptedUtc: null,
            CanOwnSearch: false,
            TimeZoneId: null,
            DefaultAdultCount: 2,
            DefaultChildCount: 0,
            DefaultInfantCount: 0,
            SessionsValidAfterUtc: null,
            Version: 1
        );

        return RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(user, ContractsJson.Default.UserResponse));
    }



    /// <summary>The database is asleep and has begun to wake.</summary>
    internal static HttpResponseMessage Waking()
    {
        return RecordingHttpHandler.Json
        (
            HttpStatusCode.ServiceUnavailable,
            JsonSerializer.Serialize
            (
                new ProblemResponse("about:blank", 503, "Warming up.", DatabaseErrors.Waking.Name, "information", "trace"),
                ContractsJson.Default.ProblemResponse
            )
        );
    }
}
