namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// The worker that last claimed work in any run, as it named itself (DESIGN §12, "What is running").
/// </summary>
/// <param name="Name">The worker's name.</param>
/// <param name="BuildVersion">The version of its build, or <see langword="null"/> when it did not say.</param>
/// <param name="LastSeenUtc">When it last claimed work.</param>
public sealed record LastWorker(string Name, string? BuildVersion, DateTimeOffset LastSeenUtc);
