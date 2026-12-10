using System.Collections;
using System.Security.Claims;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Api.Access;

/// <summary>
/// The caller of the request being served, read from the signed-in user's claims each time it is
/// asked (ADR 0005: the key is the <c>oid</c>, parsed once here into a <see cref="Guid"/>), and
/// the name and address the sign-in carries.
/// </summary>
internal sealed class RequestCaller : ICaller, ICallerIdentity
{
    private readonly IHttpContextAccessor _accessor;



    public RequestCaller(IHttpContextAccessor accessor)
    {
        ArgumentNullException.ThrowIfNull(accessor);

        _accessor = accessor;
    }



    /// <summary>
    /// The <c>oid</c> of the signed-in person, or <see langword="null"/> when nobody is signed in or
    /// the claim is not a <see cref="Guid"/>.
    /// </summary>
    public Guid? PersonId => Guid.TryParse(_accessor.HttpContext?.User.FindFirst(CallerClaims.ObjectId)?.Value, out var oid)
        ? oid
        : null;



    /// <summary>
    /// The role claims of the signed-in user, read as they are enumerated; empty when nobody is signed in.
    /// </summary>
    public IReadOnlyCollection<string> Roles => new RoleClaims(_accessor.HttpContext?.User);



    /// <summary>The <c>name</c> claim of the signed-in user, or <see langword="null"/> when there is none.</summary>
    public string? DisplayName => Claim(CallerClaims.Name);



    /// <summary>
    /// The <c>email</c> claim of the signed-in user, or failing that their <c>preferred_username</c>;
    /// <see langword="null"/> when there is neither.
    /// </summary>
    public string? Email => Claim(CallerClaims.Email) ?? Claim(CallerClaims.PreferredUsername);



    private string? Claim(string type)
    {
        return _accessor.HttpContext?.User.FindFirst(type)?.Value;
    }



    /// <summary>
    /// The values of a user's role claims, read from the user each time they are enumerated: a view,
    /// not a copy.
    /// </summary>
    private sealed class RoleClaims : IReadOnlyCollection<string>
    {
        private readonly ClaimsPrincipal? _user;



        public RoleClaims(ClaimsPrincipal? user)
        {
            _user = user;
        }



        public int Count => Values().Count();



        public IEnumerator<string> GetEnumerator()
        {
            return Values().GetEnumerator();
        }



        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }



        private IEnumerable<string> Values()
        {
            return _user?.FindAll(CallerClaims.Role).Select(claim => claim.Value) ?? [];
        }
    }
}
