namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// The API serves a contract revision this client was not built for (ADR 0010 §8). A tool prints
/// <see cref="Exception.Message"/> and exits <c>VersionMismatch</c> (5); the web host shows it as a
/// full-page state.
/// </summary>
// RCS1194 asks for the three standard constructors. None of them takes the two revisions, and the
// message is made from them.
#pragma warning disable RCS1194
public sealed class ContractMismatchException : Exception
#pragma warning restore RCS1194
{
    /// <summary>The sentence for an API older than this client.</summary>
    internal const string ApiTooOld = "The API is older than this tool. Deploy the API.";

    /// <summary>The sentence for an API newer than this client.</summary>
    internal const string ApiTooNew = "This tool is older than the API. Update it.";



    /// <summary>
    /// Makes the exception.
    /// </summary>
    /// <param name="apiRevision">The revision the API serves.</param>
    /// <param name="clientRevision">The revision this client was built for.</param>
    public ContractMismatchException(int apiRevision, int clientRevision)
        : base(IsOlder(apiRevision, clientRevision) ? ApiTooOld : ApiTooNew)
    {
        ApiRevision = apiRevision;
        ClientRevision = clientRevision;
    }



    /// <summary>The revision the API serves.</summary>
    public int ApiRevision { get; }



    /// <summary>The revision this client was built for.</summary>
    public int ClientRevision { get; }



    /// <summary>Whether the API is the side to update.</summary>
    public bool ApiIsOlder => IsOlder(ApiRevision, ClientRevision);



    private static bool IsOlder(int apiRevision, int clientRevision)
    {
        // Stryker disable once Equality : the two differ only for equal revisions, which never make this exception.
        return apiRevision < clientRevision;
    }
}
