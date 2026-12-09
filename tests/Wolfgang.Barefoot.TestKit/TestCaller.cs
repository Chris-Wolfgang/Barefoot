using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// A caller a test names: the person it says is signed in, or nobody, and the roles they hold. Both
/// can be changed while the caller is in use, as a host's caller changes from one request to the next.
/// </summary>
public sealed class TestCaller : ICaller
{
    /// <inheritdoc />
    public Guid? PersonId { get; set; }



    /// <inheritdoc />
    public IReadOnlyCollection<string> Roles { get; set; } = [];
}
