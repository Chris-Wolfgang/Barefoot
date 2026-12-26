namespace Wolfgang.Barefoot.Contracts.Issues;

/// <summary>
/// An Admin marks an Open issue resolved by hand (ADR 0008 §7; Barefoot#1028). Only a kind that
/// nothing resolves on its own may be resolved this way.
/// </summary>
/// <param name="Note">
/// Why it is resolved, for the record, at most 500 characters; <see langword="null"/> or blank for
/// none.
/// </param>
public sealed record ResolveIssueRequest(string? Note);
