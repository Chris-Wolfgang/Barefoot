using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Versioning;

namespace Wolfgang.Barefoot.Business.Versioning;

/// <summary>
/// Answers which contract the API serves (ADR 0010 §8) from constants: the contract version and
/// revision this build was compiled against, and the build version its host names.
/// </summary>
public sealed class VersionService : IVersionService
{
    private readonly VersionResponse _version;



    /// <summary>
    /// Creates the service.
    /// </summary>
    /// <param name="buildVersion">The version of the build that answers, for a person to read.</param>
    /// <exception cref="ArgumentException"><paramref name="buildVersion"/> is empty or white space.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="buildVersion"/> is <see langword="null"/>.</exception>
    public VersionService(string buildVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(buildVersion);

        _version = new VersionResponse
        (
            buildVersion,
            ContractVersion.Name,
            ContractVersion.Revision
        );
    }



    /// <inheritdoc/>
    public Task<VersionResponse> GetVersionAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(_version);
    }
}
